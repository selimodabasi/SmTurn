namespace SmTurn
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
                components.Dispose();
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            menuMain = new MenuStrip();
            mnuFile = new ToolStripMenuItem();
            mnuNew = new ToolStripMenuItem();
            mnuOpen = new ToolStripMenuItem();
            mnuSave = new ToolStripMenuItem();
            mnuSaveAs = new ToolStripMenuItem();
            mnuSep1 = new ToolStripSeparator();
            mnuExit = new ToolStripMenuItem();
            mnuView = new ToolStripMenuItem();
            mnuFit = new ToolStripMenuItem();
            mnuToolsMenu = new ToolStripMenuItem();
            mnuToolLibrary = new ToolStripMenuItem();
            mnuGCode = new ToolStripMenuItem();
            toolMain = new ToolStrip();
            btnNew = new ToolStripButton();
            btnOpen = new ToolStripButton();
            btnSave = new ToolStripButton();
            tsSep1 = new ToolStripSeparator();
            btnAddOp = new ToolStripDropDownButton();
            btnDeleteOp = new ToolStripButton();
            btnMoveUp = new ToolStripButton();
            btnMoveDown = new ToolStripButton();
            tsSep2 = new ToolStripSeparator();
            btnTools = new ToolStripButton();
            btnStock = new ToolStripButton();
            tsSep3 = new ToolStripSeparator();
            btnGCode = new ToolStripButton();
            btnSimulation = new ToolStripButton();
            btnFit = new ToolStripButton();
            statusMain = new StatusStrip();
            lblStatusPos = new ToolStripStatusLabel();
            lblStatusZoom = new ToolStripStatusLabel();
            lblStatusEntity = new ToolStripStatusLabel();
            lblStatusTool = new ToolStripStatusLabel();
            pnlLeft = new Panel();
            flpOperations = new FlowLayoutPanel();
            pnlLeftButtons = new Panel();
            btnAddOperation = new Button();
            btnDeleteOperation = new Button();
            lblOperations = new Label();
            pnlCenter = new Panel();
            picCanvas = new CamCanvas();
            pnlRight = new Panel();
            propertyGrid1 = new SmTurn.UI.Controls.OperatorPropertyGrid();

            lblProperties = new Label();
            lblToolPreview = new Label();
            toolPreview = new SmTurn.UI.Controls.ToolPreview();
            menuMain.SuspendLayout();
            toolMain.SuspendLayout();
            statusMain.SuspendLayout();
            pnlLeft.SuspendLayout();
            pnlLeftButtons.SuspendLayout();
            pnlCenter.SuspendLayout();
            pnlRight.SuspendLayout();
            SuspendLayout();
            // 
            // menuMain
            // 
            menuMain.BackColor = Color.FromArgb(30, 35, 45);
            menuMain.ForeColor = Color.White;
            menuMain.Items.AddRange(new ToolStripItem[] { mnuFile, mnuView, mnuToolsMenu });
            menuMain.Location = new Point(0, 0);
            menuMain.Name = "menuMain";
            menuMain.Size = new Size(1280, 24);
            menuMain.TabIndex = 5;
            // 
            // mnuFile
            // 
            mnuFile.DropDownItems.AddRange(new ToolStripItem[] { mnuNew, mnuOpen, mnuSave, mnuSaveAs, mnuSep1, mnuExit });
            mnuFile.Name = "mnuFile";
            mnuFile.Text = "Dosya";
            // 
            // mnuNew
            // 
            mnuNew.Name = "mnuNew";
            mnuNew.ShortcutKeys = Keys.Control | Keys.N;
            mnuNew.Text = "Yeni Proje";
            // 
            // mnuOpen
            // 
            mnuOpen.Name = "mnuOpen";
            mnuOpen.ShortcutKeys = Keys.Control | Keys.O;
            mnuOpen.Text = "Aç...";
            // 
            // mnuSave
            // 
            mnuSave.Name = "mnuSave";
            mnuSave.ShortcutKeys = Keys.Control | Keys.S;
            mnuSave.Text = "Kaydet";
            // 
            // mnuSaveAs
            // 
            mnuSaveAs.Name = "mnuSaveAs";
            mnuSaveAs.ShortcutKeys = Keys.Control | Keys.Shift | Keys.S;
            mnuSaveAs.Text = "Farklı Kaydet...";
            // 
            // mnuSep1
            // 
            mnuSep1.Name = "mnuSep1";
            // 
            // mnuExit
            // 
            mnuExit.Name = "mnuExit";
            mnuExit.Text = "Çıkış";
            // 
            // mnuView
            // 
            mnuView.DropDownItems.AddRange(new ToolStripItem[] { mnuFit });
            mnuView.Name = "mnuView";
            mnuView.Text = "Görünüm";
            // 
            // mnuFit
            // 
            mnuFit.Name = "mnuFit";
            mnuFit.ShortcutKeys = Keys.Control | Keys.D0;
            mnuFit.Text = "Ekrana Sığdır";
            // 
            // mnuToolsMenu
            // 
            mnuToolsMenu.DropDownItems.AddRange(new ToolStripItem[] { mnuToolLibrary, mnuGCode });
            mnuToolsMenu.Name = "mnuToolsMenu";
            mnuToolsMenu.Text = "Araçlar";
            // 
            // mnuToolLibrary
            // 
            mnuToolLibrary.Name = "mnuToolLibrary";
            mnuToolLibrary.ShortcutKeys = Keys.Control | Keys.T;
            mnuToolLibrary.Text = "Takım Kütüphanesi...";
            // 
            // mnuGCode
            // 
            mnuGCode.Name = "mnuGCode";
            mnuGCode.ShortcutKeys = Keys.F9;
            mnuGCode.Text = "G-Kod Üret";
            // 
            // toolMain
            // 
            toolMain.BackColor = Color.FromArgb(35, 40, 50);
            toolMain.ForeColor = Color.White;
            toolMain.GripStyle = ToolStripGripStyle.Hidden;
            toolMain.Items.AddRange(new ToolStripItem[] {
                btnNew, btnOpen, btnSave, tsSep1,
                btnAddOp, btnDeleteOp, btnMoveUp, btnMoveDown, tsSep2,
                btnTools, btnStock, tsSep3,
                btnGCode, btnSimulation, btnFit });
            toolMain.Location = new Point(0, 24);
            toolMain.Name = "toolMain";
            toolMain.Padding = new Padding(6, 2, 6, 2);
            toolMain.Size = new Size(1280, 29);
            toolMain.TabIndex = 4;
            // 
            // btnNew
            // 
            btnNew.Name = "btnNew";
            btnNew.Text = "Yeni";
            // 
            // btnOpen
            // 
            btnOpen.Name = "btnOpen";
            btnOpen.Text = "Aç";
            // 
            // btnSave
            // 
            btnSave.Name = "btnSave";
            btnSave.Text = "Kaydet";
            // 
            // tsSep1
            // 
            tsSep1.Name = "tsSep1";
            // 
            // btnAddOp
            // 
            btnAddOp.Name = "btnAddOp";
            btnAddOp.Text = "+ Operasyon";
            // 
            // btnDeleteOp
            // 
            btnDeleteOp.Name = "btnDeleteOp";
            btnDeleteOp.Text = "Sil";
            // 
            // btnMoveUp
            // 
            btnMoveUp.Name = "btnMoveUp";
            btnMoveUp.Text = "▲";
            btnMoveUp.ToolTipText = "Yukarı taşı";
            // 
            // btnMoveDown
            // 
            btnMoveDown.Name = "btnMoveDown";
            btnMoveDown.Text = "▼";
            btnMoveDown.ToolTipText = "Aşağı taşı";
            // 
            // tsSep2
            // 
            tsSep2.Name = "tsSep2";
            // 
            // btnTools
            // 
            btnTools.Name = "btnTools";
            btnTools.Text = "Takımlar";
            // 
            // btnStock
            // 
            btnStock.Name = "btnStock";
            btnStock.Text = "Ham Malzeme";
            // 
            // tsSep3
            // 
            tsSep3.Name = "tsSep3";
            // 
            // btnGCode
            // 
            btnGCode.Name = "btnGCode";
            btnGCode.Text = "G-Kod";
            // 
            // btnSimulation
            // 
            btnSimulation.Name = "btnSimulation";
            btnSimulation.Text = "▶ Simülasyon";
            // 
            // btnFit
            // 
            btnFit.Name = "btnFit";
            btnFit.Text = "Sığdır";
            // 
            // statusMain
            // 
            statusMain.BackColor = Color.FromArgb(35, 40, 50);
            statusMain.ForeColor = Color.White;
            statusMain.Items.AddRange(new ToolStripItem[] { lblStatusPos, lblStatusZoom, lblStatusEntity, lblStatusTool });
            statusMain.Location = new Point(0, 698);
            statusMain.Name = "statusMain";
            statusMain.Size = new Size(1280, 22);
            statusMain.TabIndex = 3;
            // 
            // lblStatusPos
            // 
            lblStatusPos.Name = "lblStatusPos";
            lblStatusPos.AutoSize = false;
            lblStatusPos.Size = new Size(170, 17);
            lblStatusPos.TextAlign = ContentAlignment.MiddleLeft;
            lblStatusPos.Text = "X:0.000  Z:0.000";
            // 
            // lblStatusZoom
            // 
            lblStatusZoom.Name = "lblStatusZoom";
            lblStatusZoom.AutoSize = false;
            lblStatusZoom.Size = new Size(130, 17);
            lblStatusZoom.TextAlign = ContentAlignment.MiddleLeft;
            lblStatusZoom.Text = "Ölçek: -";
            // 
            // lblStatusEntity
            // 
            lblStatusEntity.Name = "lblStatusEntity";
            lblStatusEntity.Spring = true;
            lblStatusEntity.TextAlign = ContentAlignment.MiddleLeft;
            lblStatusEntity.Text = "-";
            // 
            // lblStatusTool
            // 
            lblStatusTool.Name = "lblStatusTool";
            lblStatusTool.Text = "Takım: -";
            // 
            // pnlLeft
            // 
            pnlLeft.BackColor = Color.FromArgb(30, 35, 45);
            pnlLeft.Controls.Add(flpOperations);
            pnlLeft.Controls.Add(pnlLeftButtons);
            pnlLeft.Controls.Add(lblOperations);
            pnlLeft.Dock = DockStyle.Left;
            pnlLeft.Location = new Point(0, 53);
            pnlLeft.Name = "pnlLeft";
            pnlLeft.Size = new Size(260, 645);
            pnlLeft.TabIndex = 2;
            // 
            // flpOperations
            // 
            flpOperations.AutoScroll = true;
            flpOperations.BackColor = Color.FromArgb(30, 35, 45);
            flpOperations.Dock = DockStyle.Fill;
            flpOperations.FlowDirection = FlowDirection.TopDown;
            flpOperations.Location = new Point(0, 40);
            flpOperations.Name = "flpOperations";
            flpOperations.Padding = new Padding(8);
            flpOperations.Size = new Size(260, 553);
            flpOperations.TabIndex = 0;
            flpOperations.WrapContents = false;
            // 
            // pnlLeftButtons
            // 
            pnlLeftButtons.BackColor = Color.FromArgb(26, 30, 39);
            pnlLeftButtons.Controls.Add(btnAddOperation);
            pnlLeftButtons.Controls.Add(btnDeleteOperation);
            pnlLeftButtons.Dock = DockStyle.Bottom;
            pnlLeftButtons.Location = new Point(0, 593);
            pnlLeftButtons.Name = "pnlLeftButtons";
            pnlLeftButtons.Size = new Size(260, 52);
            pnlLeftButtons.TabIndex = 2;
            // 
            // btnAddOperation
            // 
            btnAddOperation.BackColor = Color.FromArgb(0, 122, 204);
            btnAddOperation.Cursor = Cursors.Hand;
            btnAddOperation.FlatAppearance.BorderSize = 0;
            btnAddOperation.FlatAppearance.MouseDownBackColor = Color.FromArgb(0, 100, 190);
            btnAddOperation.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 145, 255);
            btnAddOperation.FlatStyle = FlatStyle.Flat;
            btnAddOperation.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            btnAddOperation.ForeColor = Color.White;
            btnAddOperation.Location = new Point(8, 8);
            btnAddOperation.Name = "btnAddOperation";
            btnAddOperation.Size = new Size(160, 36);
            btnAddOperation.TabIndex = 0;
            btnAddOperation.Text = "+ Operasyon";
            btnAddOperation.UseVisualStyleBackColor = false;
            // 
            // btnDeleteOperation
            // 
            btnDeleteOperation.BackColor = Color.FromArgb(150, 50, 50);
            btnDeleteOperation.Cursor = Cursors.Hand;
            btnDeleteOperation.FlatAppearance.BorderSize = 0;
            btnDeleteOperation.FlatAppearance.MouseDownBackColor = Color.FromArgb(120, 40, 40);
            btnDeleteOperation.FlatAppearance.MouseOverBackColor = Color.FromArgb(180, 60, 60);
            btnDeleteOperation.FlatStyle = FlatStyle.Flat;
            btnDeleteOperation.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            btnDeleteOperation.ForeColor = Color.White;
            btnDeleteOperation.Location = new Point(174, 8);
            btnDeleteOperation.Name = "btnDeleteOperation";
            btnDeleteOperation.Size = new Size(78, 36);
            btnDeleteOperation.TabIndex = 1;
            btnDeleteOperation.Text = "Sil";
            btnDeleteOperation.UseVisualStyleBackColor = false;
            // 
            // lblOperations
            // 
            lblOperations.Dock = DockStyle.Top;
            lblOperations.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            lblOperations.ForeColor = Color.White;
            lblOperations.Location = new Point(0, 0);
            lblOperations.Name = "lblOperations";
            lblOperations.Size = new Size(260, 40);
            lblOperations.TabIndex = 1;
            lblOperations.Text = "OPERASYONLAR";
            lblOperations.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // pnlCenter
            // 
            pnlCenter.BackColor = Color.FromArgb(20, 25, 35);
            pnlCenter.Controls.Add(picCanvas);
            pnlCenter.Dock = DockStyle.Fill;
            pnlCenter.Location = new Point(260, 53);
            pnlCenter.Name = "pnlCenter";
            pnlCenter.Size = new Size(680, 645);
            pnlCenter.TabIndex = 0;
            // 
            // picCanvas
            // 
            picCanvas.BackColor = Color.FromArgb(18, 23, 30);
            picCanvas.Dock = DockStyle.Fill;
            picCanvas.Location = new Point(0, 0);
            picCanvas.Name = "picCanvas";
            picCanvas.Size = new Size(680, 645);
            picCanvas.TabIndex = 0;
            // 
            // pnlRight
            // 
            pnlRight.BackColor = Color.FromArgb(30, 35, 45);
            pnlRight.Controls.Add(propertyGrid1);
            pnlRight.Controls.Add(lblProperties);
            pnlRight.Controls.Add(lblToolPreview);
            pnlRight.Controls.Add(toolPreview);
            pnlRight.Dock = DockStyle.Right;
            pnlRight.Location = new Point(940, 53);
            pnlRight.Name = "pnlRight";
            pnlRight.Size = new Size(340, 645);
            pnlRight.TabIndex = 1;
            // 
            // propertyGrid1
            // 
            propertyGrid1.BackColor = Color.FromArgb(30, 35, 45);
            propertyGrid1.CategoryForeColor = Color.DeepSkyBlue;
            propertyGrid1.CategorySplitterColor = Color.FromArgb(45, 52, 64);
            propertyGrid1.CommandsBackColor = Color.FromArgb(30, 35, 45);
            propertyGrid1.CommandsForeColor = Color.White;
            propertyGrid1.DisabledItemForeColor = Color.FromArgb(127, 255, 255, 255);
            propertyGrid1.Dock = DockStyle.Fill;
            propertyGrid1.ForeColor = Color.White;
            propertyGrid1.HelpBackColor = Color.FromArgb(26, 30, 39);
            propertyGrid1.HelpForeColor = Color.White;
            propertyGrid1.LineColor = Color.FromArgb(45, 52, 64);
            propertyGrid1.Location = new Point(0, 36);
            propertyGrid1.Name = "propertyGrid1";
            propertyGrid1.Size = new Size(340, 349);
            propertyGrid1.TabIndex = 0;
            propertyGrid1.ToolbarVisible = false;
            propertyGrid1.ViewBackColor = Color.FromArgb(30, 35, 45);
            propertyGrid1.ViewForeColor = Color.White;
            // 
            // lblProperties
            // 
            lblProperties.Dock = DockStyle.Top;
            lblProperties.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            lblProperties.ForeColor = Color.White;
            lblProperties.Location = new Point(0, 0);
            lblProperties.Name = "lblProperties";
            lblProperties.Size = new Size(340, 36);
            lblProperties.TabIndex = 1;
            lblProperties.Text = "ÖZELLİKLER";
            lblProperties.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblToolPreview
            // 
            lblToolPreview.BackColor = Color.FromArgb(26, 30, 39);
            lblToolPreview.Dock = DockStyle.Bottom;
            lblToolPreview.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            lblToolPreview.ForeColor = Color.White;
            lblToolPreview.Location = new Point(0, 385);
            lblToolPreview.Name = "lblToolPreview";
            lblToolPreview.Size = new Size(340, 30);
            lblToolPreview.TabIndex = 2;
            lblToolPreview.Text = "TAKIM";
            lblToolPreview.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // toolPreview
            // 
            toolPreview.Dock = DockStyle.Bottom;
            toolPreview.Location = new Point(0, 415);
            toolPreview.Name = "toolPreview";
            toolPreview.Size = new Size(340, 230);
            toolPreview.TabIndex = 3;
            // 
            // Form1
            // 
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(22, 28, 36);
            ClientSize = new Size(1280, 720);
            Controls.Add(pnlCenter);
            Controls.Add(pnlRight);
            Controls.Add(pnlLeft);
            Controls.Add(statusMain);
            Controls.Add(toolMain);
            Controls.Add(menuMain);
            Font = new Font("Segoe UI", 9F);
            ForeColor = Color.White;
            MainMenuStrip = menuMain;
            MinimumSize = new Size(1000, 600);
            Name = "Form1";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "SmTurn CAM";
            WindowState = FormWindowState.Maximized;
            menuMain.ResumeLayout(false);
            menuMain.PerformLayout();
            toolMain.ResumeLayout(false);
            toolMain.PerformLayout();
            statusMain.ResumeLayout(false);
            statusMain.PerformLayout();
            pnlLeft.ResumeLayout(false);
            pnlLeftButtons.ResumeLayout(false);
            pnlCenter.ResumeLayout(false);
            pnlRight.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private MenuStrip menuMain;
        private ToolStripMenuItem mnuFile;
        private ToolStripMenuItem mnuNew;
        private ToolStripMenuItem mnuOpen;
        private ToolStripMenuItem mnuSave;
        private ToolStripMenuItem mnuSaveAs;
        private ToolStripSeparator mnuSep1;
        private ToolStripMenuItem mnuExit;
        private ToolStripMenuItem mnuView;
        private ToolStripMenuItem mnuFit;
        private ToolStripMenuItem mnuToolsMenu;
        private ToolStripMenuItem mnuToolLibrary;
        private ToolStripMenuItem mnuGCode;

        private ToolStrip toolMain;
        private ToolStripButton btnNew;
        private ToolStripButton btnOpen;
        private ToolStripButton btnSave;
        private ToolStripSeparator tsSep1;
        private ToolStripDropDownButton btnAddOp;
        private ToolStripButton btnDeleteOp;
        private ToolStripButton btnMoveUp;
        private ToolStripButton btnMoveDown;
        private ToolStripSeparator tsSep2;
        private ToolStripButton btnTools;
        private ToolStripButton btnStock;
        private ToolStripSeparator tsSep3;
        private ToolStripButton btnGCode;
        private ToolStripButton btnSimulation;
        private ToolStripButton btnFit;

        private StatusStrip statusMain;
        private ToolStripStatusLabel lblStatusPos;
        private ToolStripStatusLabel lblStatusZoom;
        private ToolStripStatusLabel lblStatusEntity;
        private ToolStripStatusLabel lblStatusTool;

        private Panel pnlLeft;
        private FlowLayoutPanel flpOperations;
        private Panel pnlLeftButtons;
        private Button btnAddOperation;
        private Button btnDeleteOperation;
        private Label lblOperations;

        private Panel pnlCenter;
        private CamCanvas picCanvas;

        private Panel pnlRight;
        private PropertyGrid propertyGrid1;
        private Label lblProperties;
        private Label lblToolPreview;
        private SmTurn.UI.Controls.ToolPreview toolPreview;
    }
}
