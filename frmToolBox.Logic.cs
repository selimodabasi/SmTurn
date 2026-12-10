using System.Globalization;
using System.Runtime.InteropServices;
using SmTurn.Core.Models;
using SmTurn.Services;
using SmTurn.UI;

namespace SmTurn;

public partial class frmToolBox
{
    private static readonly CultureInfo Tr = new("tr-TR");

    private CuttingTool? CurrentTool => grid.CurrentRow?.Tag as CuttingTool;

    // ═════════════════════════ LİSTE / FİLTRE ═════════════════════════

    private void ApplyFilter(CuttingTool? select = null)
    {
        select ??= CurrentTool;
        string q = txtSearch.Text.Trim();

        duplicateNumbers = tools
            .GroupBy(t => t.ToolNumber)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet();

        List<CuttingTool> list = tools
            .Where(t => currentCategory is null || t.Type == currentCategory)
            .Where(t => q.Length == 0 || t.Matches(q))
            .OrderBy(t => t.ToolNumber)
            .ThenBy(t => t.Name)
            .ToList();

        suppressSelection = true;
        grid.SuspendLayout();
        grid.Rows.Clear();
        foreach (CuttingTool t in list)
        {
            int i = grid.Rows.Add();
            FillRow(grid.Rows[i], t);
        }
        grid.ResumeLayout();
        suppressSelection = false;

        // Seçimi koru, yoksa ilk satırı seç
        DataGridViewRow? row = select is null ? null : FindRow(select);
        row ??= grid.Rows.Count > 0 ? grid.Rows[0] : null;

        grid.ClearSelection();
        if (row is not null)
        {
            grid.CurrentCell = row.Cells["colName"];
            row.Selected = true;
        }

        OnToolSelected();

        string cat = currentCategory is ToolType ct ? ct.GetDescription().ToUpper(Tr) : "TÜM TAKIMLAR";
        lblListTitle.Text = $"{cat}   •   {grid.Rows.Count} / {tools.Count}";

        UpdateStats();
        UpdateTitle();
        lstCategories.Invalidate();
        grid.Invalidate();
    }

    private void FillRow(DataGridViewRow row, CuttingTool t)
    {
        row.Tag = t;
        row.Cells["colT"].Value = t.TCode;
        row.Cells["colName"].Value = t.Name;
        row.Cells["colType"].Value = t.Type.GetDescription();
        row.Cells["colInsert"].Value = string.IsNullOrWhiteSpace(t.InsertCode) ? "—" : t.InsertCode;
        row.Cells["colSpec"].Value = t.SpecSummary;
        row.Cells["colHolder"].Value = string.IsNullOrWhiteSpace(t.HolderCode) ? "—" : t.HolderCode;
        row.Cells["colVc"].Value = $"{t.CuttingSpeed:0}";
        row.Cells["colF"].Value = $"{t.FeedPerRev:0.###}";

        bool dup = duplicateNumbers.Contains(t.ToolNumber);
        DataGridViewCell tc = row.Cells["colT"];
        tc.Style.Font = Theme.Mono;
        tc.Style.ForeColor = dup ? Theme.Warning : Theme.AccentHover;
        tc.ToolTipText = dup ? $"⚠ T{t.ToolNumber:00} numarası birden fazla takımda kullanılıyor!" : "";

        row.Cells["colSpec"].Style.Font = Theme.Mono;
        row.Cells["colSpec"].Style.ForeColor = Theme.TextMuted;
    }

    private void UpdateRow(CuttingTool t)
    {
        if (FindRow(t) is { } row) FillRow(row, t);
    }

    private DataGridViewRow? FindRow(CuttingTool t) =>
        grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => ReferenceEquals(r.Tag, t));

    private void OnToolSelected()
    {
        if (suppressSelection) return;

        CuttingTool? t = CurrentTool;
        preview.Tool = t;

        if (!ReferenceEquals(propGrid.SelectedObject, t))
            propGrid.SelectedObject = t;

        btnDuplicate.Enabled = t is not null;
        btnDelete.Enabled = t is not null;
        btnSelect.Enabled = t is not null;
    }

    private void UpdateStats()
    {
        int stations = tools.Select(t => t.ToolNumber).Distinct().Count();
        int dup = duplicateNumbers.Count;

        lblStats.Text =
            $"Toplam: {tools.Count} takım\n" +
            $"Kullanılan istasyon: {stations}\n" +
            (dup > 0 ? $"⚠ {dup} çakışan T numarası" : "✓ Numara çakışması yok");

        lblStats.ForeColor = dup > 0 ? Theme.Warning : Theme.TextMuted;
    }

    private void UpdateTitle()
    {
        lblSubtitle.Text =
            $"{tools.Count} takım   •   {Path.GetFileName(ToolLibraryService.DefaultPath)}" +
            (dirty ? "   •   ● Kaydedilmemiş değişiklikler" : "");
        lblSubtitle.ForeColor = dirty ? Theme.Warning : Theme.TextMuted;

        string baseTitle = selectionMode ? "Takım Seç" : "Takım Kütüphanesi";
        Text = dirty ? baseTitle + " *" : baseTitle;
    }

    private void MarkDirty()
    {
        dirty = true;
        UpdateTitle();
    }

    // ═════════════════════════ İŞLEMLER ═════════════════════════

    private void ShowNewMenu() =>
        menuNew.Show(btnNew, new Point(0, 0), ToolStripDropDownDirection.AboveRight);

    private void AddTool(ToolType type)
    {
        CuttingTool t = CuttingTool.CreateDefault(type, NextFreeNumber());
        tools.Add(t);
        MarkDirty();

        // Yeni takım görünür olsun: filtreyi uygun hale getir
        if (txtSearch.TextLength > 0) txtSearch.Clear();
        if (currentCategory is not null && currentCategory != type)
            lstCategories.SelectedIndex = (int)type + 1;

        ApplyFilter(t);
        propGrid.Focus();
        ShowStatus($"{t.TCode} • {t.Name} eklendi", Theme.Success);
    }

    private void DuplicateTool()
    {
        if (CurrentTool is not { } src) return;

        CuttingTool c = src.Clone();
        c.Name = src.Name + " (Kopya)";
        c.ToolNumber = NextFreeNumber();
        c.OffsetNumber = c.ToolNumber;

        tools.Add(c);
        MarkDirty();
        ApplyFilter(c);
        ShowStatus($"{src.TCode} çoğaltıldı → {c.TCode}", Theme.Success);
    }

    private void DeleteTool()
    {
        if (CurrentTool is not { } t) return;

        DialogResult r = MessageBox.Show(this,
            $"\"{t.TCode} • {t.Name}\" takımı silinsin mi?\n\nBu takımı kullanan operasyonlar etkilenebilir.",
            "Takımı Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (r != DialogResult.Yes) return;

        // Silindikten sonra komşu satırı seç
        int idx = grid.CurrentRow?.Index ?? -1;
        CuttingTool? next = null;
        if (idx >= 0 && idx + 1 < grid.Rows.Count) next = grid.Rows[idx + 1].Tag as CuttingTool;
        else if (idx - 1 >= 0) next = grid.Rows[idx - 1].Tag as CuttingTool;

        tools.Remove(t);
        MarkDirty();
        ApplyFilter(next);
        ShowStatus($"{t.TCode} • {t.Name} silindi", Theme.Danger);
    }

    private void ConfirmSelection()
    {
        if (!selectionMode || CurrentTool is not { } t) return;
        SelectedTool = t;
        DialogResult = DialogResult.OK; // formu kapatır
    }

    private int NextFreeNumber()
    {
        var used = tools.Select(t => t.ToolNumber).ToHashSet();
        for (int i = 1; i <= 99; i++)
            if (!used.Contains(i)) return i;
        return 99;
    }

    private void PropGrid_PropertyValueChanged(object? s, PropertyValueChangedEventArgs e)
    {
        if (propGrid.SelectedObject is not CuttingTool t) return;

        MarkDirty();
        string prop = e.ChangedItem?.PropertyDescriptor?.Name ?? "";

        switch (prop)
        {
            case nameof(CuttingTool.Type):
                if (currentCategory is not null && currentCategory != t.Type)
                    lstCategories.SelectedIndex = (int)t.Type + 1;
                ApplyFilter(t);

                // Tipe özel alanların yeniden hesaplanması için grid'i tazele
                BeginInvoke(() =>
                {
                    propGrid.SelectedObject = null;
                    propGrid.SelectedObject = t;
                    propGrid.ExpandAllGridItems();
                });
                break;

            case nameof(CuttingTool.ToolNumber):
            case nameof(CuttingTool.OffsetNumber):
                ApplyFilter(t); // sıralama ve çakışma kontrolü değişir
                if (duplicateNumbers.Contains(t.ToolNumber))
                    ShowStatus($"⚠ T{t.ToolNumber:00} başka bir takımda da kullanılıyor", Theme.Warning);
                break;

            default:
                UpdateRow(t);
                break;
        }

        preview.Invalidate();
    }

    // ═════════════════════════ DOSYA İŞLEMLERİ ═════════════════════════

    private bool SaveLibrary()
    {
        try
        {
            service.Save(tools);
            dirty = false;
            UpdateTitle();

            if (duplicateNumbers.Count > 0)
                ShowStatus($"Kaydedildi, ancak {duplicateNumbers.Count} çakışan T numarası var", Theme.Warning);
            else
                ShowStatus($"Kütüphane kaydedildi ({tools.Count} takım)", Theme.Success);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Kaydetme başarısız:\n\n{ex.Message}", "Takım Kütüphanesi",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private void ImportLibrary()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Takım Kütüphanesi İçe Aktar",
            Filter = "Takım Kütüphanesi (*.json)|*.json|Tüm Dosyalar (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        List<CuttingTool> imported;
        try
        {
            imported = service.Load(dlg.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Dosya okunamadı:\n\n{ex.Message}", "İçe Aktar",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (imported.Count == 0)
        {
            ShowStatus("Dosyada takım bulunamadı", Theme.Warning);
            return;
        }

        DialogResult r = MessageBox.Show(this,
            $"{imported.Count} takım bulundu.\n\n" +
            "Evet  →  Mevcut kütüphaneye ekle\n" +
            "Hayır  →  Mevcut kütüphaneyi değiştir",
            "İçe Aktar", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        if (r == DialogResult.Cancel) return;
        if (r == DialogResult.No) tools.Clear();

        foreach (CuttingTool t in imported)
        {
            if (tools.Any(x => x.Id == t.Id)) t.Id = Guid.NewGuid();
            tools.Add(t);
        }

        MarkDirty();
        ApplyFilter(imported[0]);
        ShowStatus($"{imported.Count} takım içe aktarıldı", Theme.Success);
    }

    private void ExportLibrary()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "Takım Kütüphanesini Dışa Aktar",
            Filter = "Takım Kütüphanesi (*.json)|*.json",
            FileName = $"SmTurn_Takimlar_{DateTime.Now:yyyyMMdd}.json"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            service.Save(tools, dlg.FileName);
            ShowStatus($"{tools.Count} takım dışa aktarıldı → {Path.GetFileName(dlg.FileName)}", Theme.Success);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Dışa aktarma başarısız:\n\n{ex.Message}", "Dışa Aktar",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ═════════════════════════ YARDIMCILAR ═════════════════════════

    private void ShowStatus(string text, Color color)
    {
        lblStatus.Text = "●  " + text;
        lblStatus.ForeColor = color;
        statusTimer.Stop();
        statusTimer.Start();
    }

    private static DataGridViewTextBoxColumn FillCol(string name, string header, int minWidth, float weight) => new()
    {
        Name = name,
        HeaderText = header,
        MinimumWidth = minWidth,
        FillWeight = weight,
        SortMode = DataGridViewColumnSortMode.NotSortable
    };

    private static DataGridViewTextBoxColumn FixedCol(string name, string header, int width, bool right = false)
    {
        var c = new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = header,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            Width = width,
            MinimumWidth = Math.Max(2, width),
            SortMode = DataGridViewColumnSortMode.NotSortable
        };

        if (width < 20)
            c.DefaultCellStyle.Padding = Padding.Empty;

        if (right)
        {
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
        return c;
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string? pszSubIdList);

    /// <summary>Windows 10/11'de kaydırma çubuklarını koyu temaya çevirir.</summary>
    private void ApplyDarkScrollBars()
    {
        try
        {
            foreach (Control c in new Control[] { grid, lstCategories, propGrid })
            {
                SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
                foreach (Control child in c.Controls)
                    SetWindowTheme(child.Handle, "DarkMode_Explorer", null);
            }
        }
        catch
        {
            // Eski Windows sürümlerinde desteklenmez, sorun değil
        }
    }
}
