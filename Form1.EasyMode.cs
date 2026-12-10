using SmTurn.UI.Controls;

namespace SmTurn;

public partial class Form1
{
    private RingBar? ringBar;
    private bool ringBusy;

    private void InitEasyMode()
    {
        ringBar = new RingBar { Dock = DockStyle.Top };
        var host = picCanvas.Parent ?? this;
        host.Controls.Add(ringBar);
        picCanvas.BringToFront();          // Fill olan tuval şeridin altında kalsın

        ringBar.ModeChanged += (_, _) =>
        {
            project.Ring.Enabled = ringBar.EasyMode;
            MarkDirty();
            SyncRingBar();
        };
        ringBar.SystemChanged += (_, _) =>
        {
            project.Ring.System = ringBar.SizeSystem;
            MarkDirty();
            SyncRingBar();
        };
        ringBar.InnerDiaRequested += d => RingEdit(() => RingResizer.ApplyInnerDia(project, process, d),
            "Bu projede iç çap bulunamadı veya ölçü çok küçük.");
        ringBar.WidthRequested += w => RingEdit(() => RingResizer.ApplyWidth(project, w),
            "Genişlik uygulanamadı.");
    }

    private void RingEdit(Func<bool> action, string error)
    {
        if (ringBusy) return;
        ringBusy = true;
        try
        {
            if (!action())
            {
                MessageBox.Show(this, error, "Kolay Mod", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Recompute();
            RefreshGrids();
            MarkDirty();
            UpdateToolPreview();
            if (!userView) FitView();
            picCanvas.Invalidate();
        }
        finally
        {
            ringBusy = false;
            UpdateStatus();                 // SyncRingBar'ı da çağırır
        }
    }

    private void SyncRingBar()
    {
        if (ringBar is null || ringBusy) return;
        project.Ring ??= new RingSettings();
        ringBar.Sync(project.Ring.Enabled, project.Ring.System,
                     RingResizer.MeasureInnerDia(project, process),
                                          RingResizer.RingWidthOf(project));

    }
}
