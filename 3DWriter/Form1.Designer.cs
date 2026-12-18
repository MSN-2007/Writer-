namespace _3DWriter
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Form1));
            this.menuStrip1 = new System.Windows.Forms.MenuStrip();
            this.fileToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.resetDefaultsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStripMenuItem1 = new System.Windows.Forms.ToolStripSeparator();
            this.exitToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.settingsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.machineProfileToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.toolsToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.simulateGCodeToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.calibrationPageToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.editorToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.aboutToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            this.aboutToolStripMenuItem1 = new System.Windows.Forms.ToolStripMenuItem();
            this.toolStrip1 = new System.Windows.Forms.ToolStrip();
            this.toolStripLabel1 = new System.Windows.Forms.ToolStripLabel();
            this.FontComboBox = new System.Windows.Forms.ToolStripComboBox();
            this.toolStripButton1 = new System.Windows.Forms.ToolStripButton();
            this.toolStripSeparator1 = new System.Windows.Forms.ToolStripSeparator();
            this.toolStripButton2 = new System.Windows.Forms.ToolStripButton();
            this.label1 = new System.Windows.Forms.Label();
            this.tb_input = new System.Windows.Forms.TextBox();
            this.button1 = new System.Windows.Forms.Button();
            this.panel2 = new System.Windows.Forms.Panel();
            this.label34 = new System.Windows.Forms.Label();
            this.lbl_font_height = new System.Windows.Forms.Label();
            this.preview_mag4 = new System.Windows.Forms.RadioButton();
            this.preview_mag2 = new System.Windows.Forms.RadioButton();
            this.preview_mag1 = new System.Windows.Forms.RadioButton();
            this.label30 = new System.Windows.Forms.Label();
            this.label29 = new System.Windows.Forms.Label();
            this.label28 = new System.Windows.Forms.Label();
            this.panel1 = new System.Windows.Forms.Panel();
            this.btnCalibration = new System.Windows.Forms.Button();
            this.btnSimulate = new System.Windows.Forms.Button();
            this.btnMachineProfile = new System.Windows.Forms.Button();
            this.chkSwapXY = new System.Windows.Forms.CheckBox();
            this.chkInvertY = new System.Windows.Forms.CheckBox();
            this.chkInvertX = new System.Windows.Forms.CheckBox();
            this.labelPenWaitUnit = new System.Windows.Forms.Label();
            this.penwait = new System.Windows.Forms.TextBox();
            this.labelPenWait = new System.Windows.Forms.Label();
            this.label3 = new System.Windows.Forms.Label();
            this.label4 = new System.Windows.Forms.Label();
            this.label27 = new System.Windows.Forms.Label();
            this.label5 = new System.Windows.Forms.Label();
            this.label26 = new System.Windows.Forms.Label();
            this.bedwidth = new System.Windows.Forms.TextBox();
            this.label25 = new System.Windows.Forms.Label();
            this.beddepth = new System.Windows.Forms.TextBox();
            this.letspacing = new System.Windows.Forms.TextBox();
            this.label6 = new System.Windows.Forms.Label();
            this.label24 = new System.Windows.Forms.Label();
            this.label7 = new System.Windows.Forms.Label();
            this.lspacing = new System.Windows.Forms.TextBox();
            this.label_mode_up = new System.Windows.Forms.Label();
            this.label23 = new System.Windows.Forms.Label();
            this.label_mode_down = new System.Windows.Forms.Label();
            this.penup = new System.Windows.Forms.TextBox();
            this.label18 = new System.Windows.Forms.Label();
            this.pendown = new System.Windows.Forms.TextBox();
            this.label19 = new System.Windows.Forms.Label();
            this.label_mode_up_text = new System.Windows.Forms.Label();
            this.offsety = new System.Windows.Forms.TextBox();
            this.label_mode_down_text = new System.Windows.Forms.Label();
            this.offsetx = new System.Windows.Forms.TextBox();
            this.button2 = new System.Windows.Forms.Button();
            this.label20 = new System.Windows.Forms.Label();
            this.label15 = new System.Windows.Forms.Label();
            this.label21 = new System.Windows.Forms.Label();
            this.label14 = new System.Windows.Forms.Label();
            this.tspeed = new System.Windows.Forms.TextBox();
            this.dspeed = new System.Windows.Forms.TextBox();
            this.label13 = new System.Windows.Forms.Label();
            this.label12 = new System.Windows.Forms.Label();
            this.dryrun = new System.Windows.Forms.CheckBox();
            this.label16 = new System.Windows.Forms.Label();
            this.label22 = new System.Windows.Forms.Label();
            this.fontscale_value = new System.Windows.Forms.Label();
            this.trackBar1 = new System.Windows.Forms.TrackBar();
            this.label17 = new System.Windows.Forms.Label();
            this.pb_preview = new System.Windows.Forms.PictureBox();
            this.label2 = new System.Windows.Forms.Label();
            this.statusStrip1 = new System.Windows.Forms.StatusStrip();
            this.toolStripStatusLabel1 = new System.Windows.Forms.ToolStripStatusLabel();
            this.toolStripStatusLabel3 = new System.Windows.Forms.ToolStripStatusLabel();
            this.toolStripStatusLabel2 = new System.Windows.Forms.ToolStripStatusLabel();
            this.toolStripStatusLabel4 = new System.Windows.Forms.ToolStripStatusLabel();
            this.menuStrip1.SuspendLayout();
            this.toolStrip1.SuspendLayout();
            this.panel2.SuspendLayout();
            this.panel1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.trackBar1)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.pb_preview)).BeginInit();
            this.statusStrip1.SuspendLayout();
            this.SuspendLayout();
            // 
            // menuStrip1
            // 
            this.menuStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.fileToolStripMenuItem,
            this.settingsToolStripMenuItem,
            this.toolsToolStripMenuItem,
            this.editorToolStripMenuItem,
            this.aboutToolStripMenuItem});
            this.menuStrip1.Location = new System.Drawing.Point(0, 0);
            this.menuStrip1.Name = "menuStrip1";
            this.menuStrip1.Size = new System.Drawing.Size(1120, 24);
            this.menuStrip1.TabIndex = 0;
            this.menuStrip1.Text = "menuStrip1";
            // 
            // fileToolStripMenuItem
            // 
            this.fileToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.resetDefaultsToolStripMenuItem,
            this.toolStripMenuItem1,
            this.exitToolStripMenuItem});
            this.fileToolStripMenuItem.Name = "fileToolStripMenuItem";
            this.fileToolStripMenuItem.Size = new System.Drawing.Size(37, 20);
            this.fileToolStripMenuItem.Text = "&File";
            // 
            // resetDefaultsToolStripMenuItem
            // 
            this.resetDefaultsToolStripMenuItem.Name = "resetDefaultsToolStripMenuItem";
            this.resetDefaultsToolStripMenuItem.Size = new System.Drawing.Size(152, 22);
            this.resetDefaultsToolStripMenuItem.Text = "&Reset defaults";
            this.resetDefaultsToolStripMenuItem.Click += new System.EventHandler(this.resetDefaultsToolStripMenuItem_Click);
            // 
            // toolStripMenuItem1
            // 
            this.toolStripMenuItem1.Name = "toolStripMenuItem1";
            this.toolStripMenuItem1.Size = new System.Drawing.Size(149, 6);
            // 
            // exitToolStripMenuItem
            // 
            this.exitToolStripMenuItem.Name = "exitToolStripMenuItem";
            this.exitToolStripMenuItem.Size = new System.Drawing.Size(152, 22);
            this.exitToolStripMenuItem.Text = "E&xit";
            this.exitToolStripMenuItem.Click += new System.EventHandler(this.exitToolStripMenuItem_Click);
            // 
            // settingsToolStripMenuItem
            // 
            this.settingsToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.machineProfileToolStripMenuItem});
            this.settingsToolStripMenuItem.Name = "settingsToolStripMenuItem";
            this.settingsToolStripMenuItem.Size = new System.Drawing.Size(61, 20);
            this.settingsToolStripMenuItem.Text = "&Settings";
            // 
            // machineProfileToolStripMenuItem
            // 
            this.machineProfileToolStripMenuItem.Name = "machineProfileToolStripMenuItem";
            this.machineProfileToolStripMenuItem.Size = new System.Drawing.Size(165, 22);
            this.machineProfileToolStripMenuItem.Text = "&Machine Profile...";
            this.machineProfileToolStripMenuItem.Click += new System.EventHandler(this.machineProfileToolStripMenuItem_Click);
            // 
            // toolsToolStripMenuItem
            // 
            this.toolsToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.simulateGCodeToolStripMenuItem,
            this.calibrationPageToolStripMenuItem});
            this.toolsToolStripMenuItem.Name = "toolsToolStripMenuItem";
            this.toolsToolStripMenuItem.Size = new System.Drawing.Size(47, 20);
            this.toolsToolStripMenuItem.Text = "&Tools";
            // 
            // simulateGCodeToolStripMenuItem
            // 
            this.simulateGCodeToolStripMenuItem.Name = "simulateGCodeToolStripMenuItem";
            this.simulateGCodeToolStripMenuItem.Size = new System.Drawing.Size(172, 22);
            this.simulateGCodeToolStripMenuItem.Text = "&G-Code Simulator...";
            this.simulateGCodeToolStripMenuItem.Click += new System.EventHandler(this.btnSimulate_Click);
            // 
            // calibrationPageToolStripMenuItem
            // 
            this.calibrationPageToolStripMenuItem.Name = "calibrationPageToolStripMenuItem";
            this.calibrationPageToolStripMenuItem.Size = new System.Drawing.Size(172, 22);
            this.calibrationPageToolStripMenuItem.Text = "&Calibration Page";
            this.calibrationPageToolStripMenuItem.Click += new System.EventHandler(this.btnCalibration_Click);
            // 
            // editorToolStripMenuItem
            // 
            this.editorToolStripMenuItem.Enabled = false;
            this.editorToolStripMenuItem.Name = "editorToolStripMenuItem";
            this.editorToolStripMenuItem.Size = new System.Drawing.Size(77, 20);
            this.editorToolStripMenuItem.Text = "&Font Editor";
            this.editorToolStripMenuItem.Click += new System.EventHandler(this.editorToolStripMenuItem_Click);
            // 
            // aboutToolStripMenuItem
            // 
            this.aboutToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.aboutToolStripMenuItem1});
            this.aboutToolStripMenuItem.Name = "aboutToolStripMenuItem";
            this.aboutToolStripMenuItem.Size = new System.Drawing.Size(44, 20);
            this.aboutToolStripMenuItem.Text = "&Help";
            // 
            // aboutToolStripMenuItem1
            // 
            this.aboutToolStripMenuItem1.Name = "aboutToolStripMenuItem1";
            this.aboutToolStripMenuItem1.Size = new System.Drawing.Size(165, 22);
            this.aboutToolStripMenuItem1.Text = "&About 3DWriter";
            this.aboutToolStripMenuItem1.Click += new System.EventHandler(this.aboutToolStripMenuItem1_Click);
            // 
            // toolStrip1
            // 
            this.toolStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.toolStripLabel1,
            this.FontComboBox,
            this.toolStripButton1,
            this.toolStripSeparator1,
            this.toolStripButton2});
            this.toolStrip1.Location = new System.Drawing.Point(0, 24);
            this.toolStrip1.Name = "toolStrip1";
            this.toolStrip1.Size = new System.Drawing.Size(1120, 25);
            this.toolStrip1.TabIndex = 2;
            this.toolStrip1.Text = "toolStrip1";
            // 
            // toolStripLabel1
            // 
            this.toolStripLabel1.Name = "toolStripLabel1";
            this.toolStripLabel1.Size = new System.Drawing.Size(31, 22);
            this.toolStripLabel1.Text = "Font";
            // 
            // FontComboBox
            // 
            this.FontComboBox.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.FontComboBox.Name = "FontComboBox";
            this.FontComboBox.Size = new System.Drawing.Size(121, 25);
            this.FontComboBox.ToolTipText = "Choose your font";
            this.FontComboBox.SelectedIndexChanged += new System.EventHandler(this.FontComboBox_SelectedIndexChanged);
            // 
            // toolStripButton1
            // 
            this.toolStripButton1.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.toolStripButton1.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.toolStripButton1.Name = "toolStripButton1";
            this.toolStripButton1.Size = new System.Drawing.Size(52, 22);
            this.toolStripButton1.Text = "Preview";
            this.toolStripButton1.Click += new System.EventHandler(this.toolStripButton1_Click);
            // 
            // toolStripSeparator1
            // 
            this.toolStripSeparator1.Name = "toolStripSeparator1";
            this.toolStripSeparator1.Size = new System.Drawing.Size(6, 25);
            // 
            // toolStripButton2
            // 
            this.toolStripButton2.CheckOnClick = true;
            this.toolStripButton2.DisplayStyle = System.Windows.Forms.ToolStripItemDisplayStyle.Text;
            this.toolStripButton2.Image = ((System.Drawing.Image)(resources.GetObject("toolStripButton2.Image")));
            this.toolStripButton2.ImageTransparentColor = System.Drawing.Color.Magenta;
            this.toolStripButton2.Name = "toolStripButton2";
            this.toolStripButton2.Size = new System.Drawing.Size(79, 22);
            this.toolStripButton2.Text = "Simple Fonts";
            this.toolStripButton2.ToolTipText = "Simple Fonts are KNOWN to be working well";
            this.toolStripButton2.Click += new System.EventHandler(this.toolStripButton2_Click);
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label1.Location = new System.Drawing.Point(12, 12);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(65, 16);
            this.label1.TabIndex = 0;
            this.label1.Text = "Text Input";
            // 
            // tb_input
            // 
            this.tb_input.Location = new System.Drawing.Point(15, 28);
            this.tb_input.Multiline = true;
            this.tb_input.Name = "tb_input";
            this.tb_input.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.tb_input.Size = new System.Drawing.Size(367, 282);
            this.tb_input.TabIndex = 1;
            this.tb_input.Text = "Welcome to 3DWriter!";
            // 
            // button1
            // 
            this.button1.Location = new System.Drawing.Point(274, 398);
            this.button1.Name = "button1";
            this.button1.Size = new System.Drawing.Size(108, 36);
            this.button1.TabIndex = 2;
            this.button1.Text = "Preview";
            this.button1.UseVisualStyleBackColor = true;
            this.button1.Click += new System.EventHandler(this.button1_Click);
            // 
            // panel2
            // 
            this.panel2.AutoScroll = true;
            this.panel2.Controls.Add(this.label34);
            this.panel2.Controls.Add(this.lbl_font_height);
            this.panel2.Controls.Add(this.preview_mag4);
            this.panel2.Controls.Add(this.preview_mag2);
            this.panel2.Controls.Add(this.preview_mag1);
            this.panel2.Controls.Add(this.label30);
            this.panel2.Controls.Add(this.label29);
            this.panel2.Controls.Add(this.label28);
            this.panel2.Controls.Add(this.panel1);
            this.panel2.Controls.Add(this.label22);
            this.panel2.Controls.Add(this.fontscale_value);
            this.panel2.Controls.Add(this.trackBar1);
            this.panel2.Controls.Add(this.label17);
            this.panel2.Controls.Add(this.pb_preview);
            this.panel2.Controls.Add(this.label2);
            this.panel2.Controls.Add(this.button1);
            this.panel2.Controls.Add(this.label1);
            this.panel2.Controls.Add(this.tb_input);
            this.panel2.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panel2.Location = new System.Drawing.Point(0, 49);
            this.panel2.Name = "panel2";
            this.panel2.Size = new System.Drawing.Size(1120, 495);
            this.panel2.TabIndex = 4;
            // 
            // label34
            // 
            this.label34.Location = new System.Drawing.Point(358, 322);
            this.label34.Name = "label34";
            this.label34.Size = new System.Drawing.Size(24, 13);
            this.label34.TabIndex = 57;
            this.label34.Text = "mm";
            this.label34.TextAlign = System.Drawing.ContentAlignment.TopRight;
            // 
            // lbl_font_height
            // 
            this.lbl_font_height.Location = new System.Drawing.Point(315, 322);
            this.lbl_font_height.Name = "lbl_font_height";
            this.lbl_font_height.Size = new System.Drawing.Size(37, 13);
            this.lbl_font_height.TabIndex = 56;
            this.lbl_font_height.Text = "0";
            this.lbl_font_height.TextAlign = System.Drawing.ContentAlignment.TopRight;
            // 
            // preview_mag4
            // 
            this.preview_mag4.AutoSize = true;
            this.preview_mag4.Location = new System.Drawing.Point(594, 11);
            this.preview_mag4.Name = "preview_mag4";
            this.preview_mag4.Size = new System.Drawing.Size(36, 17);
            this.preview_mag4.TabIndex = 55;
            this.preview_mag4.TabStop = true;
            this.preview_mag4.Text = "4x";
            this.preview_mag4.UseVisualStyleBackColor = true;
            this.preview_mag4.Click += new System.EventHandler(this.preview_mag4_Click);
            // 
            // preview_mag2
            // 
            this.preview_mag2.AutoSize = true;
            this.preview_mag2.Location = new System.Drawing.Point(552, 11);
            this.preview_mag2.Name = "preview_mag2";
            this.preview_mag2.Size = new System.Drawing.Size(36, 17);
            this.preview_mag2.TabIndex = 54;
            this.preview_mag2.TabStop = true;
            this.preview_mag2.Text = "2x";
            this.preview_mag2.UseVisualStyleBackColor = true;
            this.preview_mag2.Click += new System.EventHandler(this.preview_mag2_Click);
            // 
            // preview_mag1
            // 
            this.preview_mag1.AutoSize = true;
            this.preview_mag1.Location = new System.Drawing.Point(510, 11);
            this.preview_mag1.Name = "preview_mag1";
            this.preview_mag1.Size = new System.Drawing.Size(36, 17);
            this.preview_mag1.TabIndex = 53;
            this.preview_mag1.TabStop = true;
            this.preview_mag1.Text = "1x";
            this.preview_mag1.UseVisualStyleBackColor = true;
            this.preview_mag1.Click += new System.EventHandler(this.preview_mag1_Click);
            // 
            // label30
            // 
            this.label30.AutoSize = true;
            this.label30.Location = new System.Drawing.Point(15, 420);
            this.label30.Name = "label30";
            this.label30.Size = new System.Drawing.Size(70, 13);
            this.label30.TabIndex = 52;
            this.label30.Text = "Title: 18.5mm";
            this.label30.DoubleClick += new System.EventHandler(this.label30_DoubleClick);
            // 
            // label29
            // 
            this.label29.AutoSize = true;
            this.label29.Location = new System.Drawing.Point(15, 401);
            this.label29.Name = "label29";
            this.label29.Size = new System.Drawing.Size(111, 13);
            this.label29.TabIndex = 51;
            this.label29.Text = "Letter Heading: 13mm";
            this.label29.DoubleClick += new System.EventHandler(this.label29_DoubleClick);
            // 
            // label28
            // 
            this.label28.AutoSize = true;
            this.label28.Location = new System.Drawing.Point(15, 382);
            this.label28.Name = "label28";
            this.label28.Size = new System.Drawing.Size(107, 13);
            this.label28.TabIndex = 50;
            this.label28.Text = "Letter Writing: 7.5mm";
            this.label28.DoubleClick += new System.EventHandler(this.label28_DoubleClick);
            // 
            // panel1
            // 
            this.panel1.Controls.Add(this.btnCalibration);
            this.panel1.Controls.Add(this.btnSimulate);
            this.panel1.Controls.Add(this.btnMachineProfile);
            this.panel1.Controls.Add(this.chkSwapXY);
            this.panel1.Controls.Add(this.chkInvertY);
            this.panel1.Controls.Add(this.chkInvertX);
            this.panel1.Controls.Add(this.labelPenWaitUnit);
            this.panel1.Controls.Add(this.penwait);
            this.panel1.Controls.Add(this.labelPenWait);
            this.panel1.Controls.Add(this.label3);
            this.panel1.Controls.Add(this.label4);
            this.panel1.Controls.Add(this.label27);
            this.panel1.Controls.Add(this.label5);
            this.panel1.Controls.Add(this.label26);
            this.panel1.Controls.Add(this.bedwidth);
            this.panel1.Controls.Add(this.label25);
            this.panel1.Controls.Add(this.beddepth);
            this.panel1.Controls.Add(this.letspacing);
            this.panel1.Controls.Add(this.label6);
            this.panel1.Controls.Add(this.label24);
            this.panel1.Controls.Add(this.label7);
            this.panel1.Controls.Add(this.lspacing);
            this.panel1.Controls.Add(this.label_mode_up);
            this.panel1.Controls.Add(this.label23);
            this.panel1.Controls.Add(this.label_mode_down);
            this.panel1.Controls.Add(this.penup);
            this.panel1.Controls.Add(this.label18);
            this.panel1.Controls.Add(this.pendown);
            this.panel1.Controls.Add(this.label19);
            this.panel1.Controls.Add(this.label_mode_up_text);
            this.panel1.Controls.Add(this.offsety);
            this.panel1.Controls.Add(this.label_mode_down_text);
            this.panel1.Controls.Add(this.offsetx);
            this.panel1.Controls.Add(this.button2);
            this.panel1.Controls.Add(this.label20);
            this.panel1.Controls.Add(this.label15);
            this.panel1.Controls.Add(this.label21);
            this.panel1.Controls.Add(this.label14);
            this.panel1.Controls.Add(this.tspeed);
            this.panel1.Controls.Add(this.dspeed);
            this.panel1.Controls.Add(this.label13);
            this.panel1.Controls.Add(this.label12);
            this.panel1.Controls.Add(this.dryrun);
            this.panel1.Controls.Add(this.label16);
            this.panel1.Dock = System.Windows.Forms.DockStyle.Right;
            this.panel1.Location = new System.Drawing.Point(872, 0);
            this.panel1.Name = "panel1";
            this.panel1.Size = new System.Drawing.Size(248, 495);
            this.panel1.TabIndex = 49;
            // 
            // btnCalibration
            // 
            this.btnCalibration.Location = new System.Drawing.Point(128, 424);
            this.btnCalibration.Name = "btnCalibration";
            this.btnCalibration.Size = new System.Drawing.Size(108, 32);
            this.btnCalibration.TabIndex = 58;
            this.btnCalibration.Text = "Calibration Page";
            this.btnCalibration.UseVisualStyleBackColor = true;
            this.btnCalibration.Click += new System.EventHandler(this.btnCalibration_Click);
            // 
            // btnSimulate
            // 
            this.btnSimulate.Location = new System.Drawing.Point(14, 424);
            this.btnSimulate.Name = "btnSimulate";
            this.btnSimulate.Size = new System.Drawing.Size(108, 32);
            this.btnSimulate.TabIndex = 57;
            this.btnSimulate.Text = "Simulate GCode";
            this.btnSimulate.UseVisualStyleBackColor = true;
            this.btnSimulate.Click += new System.EventHandler(this.btnSimulate_Click);
            // 
            // btnMachineProfile
            // 
            this.btnMachineProfile.Location = new System.Drawing.Point(122, 8);
            this.btnMachineProfile.Name = "btnMachineProfile";
            this.btnMachineProfile.Size = new System.Drawing.Size(114, 24);
            this.btnMachineProfile.TabIndex = 56;
            this.btnMachineProfile.Text = "Machine Profile...";
            this.btnMachineProfile.UseVisualStyleBackColor = true;
            this.btnMachineProfile.Click += new System.EventHandler(this.machineProfileToolStripMenuItem_Click);
            // 
            // chkSwapXY
            // 
            this.chkSwapXY.AutoSize = true;
            this.chkSwapXY.Location = new System.Drawing.Point(186, 328);
            this.chkSwapXY.Name = "chkSwapXY";
            this.chkSwapXY.Size = new System.Drawing.Size(53, 17);
            this.chkSwapXY.TabIndex = 55;
            this.chkSwapXY.Text = "Swap";
            this.chkSwapXY.UseVisualStyleBackColor = true;
            this.chkSwapXY.CheckedChanged += new System.EventHandler(this.AxisMapping_CheckedChanged);
            // 
            // chkInvertY
            // 
            this.chkInvertY.AutoSize = true;
            this.chkInvertY.Location = new System.Drawing.Point(132, 328);
            this.chkInvertY.Name = "chkInvertY";
            this.chkInvertY.Size = new System.Drawing.Size(50, 17);
            this.chkInvertY.TabIndex = 54;
            this.chkInvertY.Text = "Inv Y";
            this.chkInvertY.UseVisualStyleBackColor = true;
            this.chkInvertY.CheckedChanged += new System.EventHandler(this.AxisMapping_CheckedChanged);
            // 
            // chkInvertX
            // 
            this.chkInvertX.AutoSize = true;
            this.chkInvertX.Location = new System.Drawing.Point(78, 328);
            this.chkInvertX.Name = "chkInvertX";
            this.chkInvertX.Size = new System.Drawing.Size(50, 17);
            this.chkInvertX.TabIndex = 53;
            this.chkInvertX.Text = "Inv X";
            this.chkInvertX.UseVisualStyleBackColor = true;
            this.chkInvertX.CheckedChanged += new System.EventHandler(this.AxisMapping_CheckedChanged);
            // 
            // labelPenWaitUnit
            // 
            this.labelPenWaitUnit.AutoSize = true;
            this.labelPenWaitUnit.Location = new System.Drawing.Point(170, 196);
            this.labelPenWaitUnit.Name = "labelPenWaitUnit";
            this.labelPenWaitUnit.Size = new System.Drawing.Size(24, 13);
            this.labelPenWaitUnit.TabIndex = 52;
            this.labelPenWaitUnit.Text = "sec";
            // 
            // penwait
            // 
            this.penwait.Location = new System.Drawing.Point(102, 193);
            this.penwait.Name = "penwait";
            this.penwait.Size = new System.Drawing.Size(62, 20);
            this.penwait.TabIndex = 51;
            // 
            // labelPenWait
            // 
            this.labelPenWait.AutoSize = true;
            this.labelPenWait.Location = new System.Drawing.Point(18, 196);
            this.labelPenWait.Name = "labelPenWait";
            this.labelPenWait.Size = new System.Drawing.Size(51, 13);
            this.labelPenWait.TabIndex = 50;
            this.labelPenWait.Text = "Pen wait";
            // 
            // label3
            // 
            this.label3.AutoSize = true;
            this.label3.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label3.Location = new System.Drawing.Point(13, 12);
            this.label3.Name = "label3";
            this.label3.Size = new System.Drawing.Size(89, 16);
            this.label3.TabIndex = 5;
            this.label3.Text = "GRBL Plotter";
            // 
            // label4
            // 
            this.label4.AutoSize = true;
            this.label4.Location = new System.Drawing.Point(18, 43);
            this.label4.Name = "label4";
            this.label4.Size = new System.Drawing.Size(45, 13);
            this.label4.TabIndex = 6;
            this.label4.Text = "Page W";
            // 
            // label27
            // 
            this.label27.AutoSize = true;
            this.label27.Location = new System.Drawing.Point(170, 302);
            this.label27.Name = "label27";
            this.label27.Size = new System.Drawing.Size(29, 13);
            this.label27.TabIndex = 47;
            this.label27.Text = "units";
            // 
            // label5
            // 
            this.label5.AutoSize = true;
            this.label5.Location = new System.Drawing.Point(18, 66);
            this.label5.Name = "label5";
            this.label5.Size = new System.Drawing.Size(43, 13);
            this.label5.TabIndex = 7;
            this.label5.Text = "Page H";
            // 
            // label26
            // 
            this.label26.AutoSize = true;
            this.label26.Location = new System.Drawing.Point(170, 279);
            this.label26.Name = "label26";
            this.label26.Size = new System.Drawing.Size(29, 13);
            this.label26.TabIndex = 46;
            this.label26.Text = "units";
            // 
            // bedwidth
            // 
            this.bedwidth.Location = new System.Drawing.Point(102, 40);
            this.bedwidth.Name = "bedwidth";
            this.bedwidth.Size = new System.Drawing.Size(62, 20);
            this.bedwidth.TabIndex = 8;
            this.bedwidth.TextChanged += new System.EventHandler(this.bedwidth_TextChanged);
            // 
            // label25
            // 
            this.label25.AutoSize = true;
            this.label25.Location = new System.Drawing.Point(18, 355);
            this.label25.Name = "label25";
            this.label25.Size = new System.Drawing.Size(41, 13);
            this.label25.TabIndex = 45;
            this.label25.Text = "Dry run";
            // 
            // beddepth
            // 
            this.beddepth.Location = new System.Drawing.Point(102, 63);
            this.beddepth.Name = "beddepth";
            this.beddepth.Size = new System.Drawing.Size(62, 20);
            this.beddepth.TabIndex = 9;
            this.beddepth.TextChanged += new System.EventHandler(this.beddepth_TextChanged);
            // 
            // letspacing
            // 
            this.letspacing.Location = new System.Drawing.Point(102, 299);
            this.letspacing.Name = "letspacing";
            this.letspacing.Size = new System.Drawing.Size(62, 20);
            this.letspacing.TabIndex = 44;
            // 
            // label6
            // 
            this.label6.AutoSize = true;
            this.label6.Location = new System.Drawing.Point(170, 43);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(23, 13);
            this.label6.TabIndex = 10;
            this.label6.Text = "mm";
            // 
            // label24
            // 
            this.label24.AutoSize = true;
            this.label24.Location = new System.Drawing.Point(18, 302);
            this.label24.Name = "label24";
            this.label24.Size = new System.Drawing.Size(76, 13);
            this.label24.TabIndex = 43;
            this.label24.Text = "Letter Spacing";
            // 
            // label7
            // 
            this.label7.AutoSize = true;
            this.label7.Location = new System.Drawing.Point(170, 66);
            this.label7.Name = "label7";
            this.label7.Size = new System.Drawing.Size(23, 13);
            this.label7.TabIndex = 11;
            this.label7.Text = "mm";
            // 
            // lspacing
            // 
            this.lspacing.Location = new System.Drawing.Point(102, 276);
            this.lspacing.Name = "lspacing";
            this.lspacing.Size = new System.Drawing.Size(62, 20);
            this.lspacing.TabIndex = 42;
            // 
            // label_mode_up
            // 
            this.label_mode_up.AutoSize = true;
            this.label_mode_up.Location = new System.Drawing.Point(18, 150);
            this.label_mode_up.Name = "label_mode_up";
            this.label_mode_up.Size = new System.Drawing.Size(41, 13);
            this.label_mode_up.TabIndex = 12;
            this.label_mode_up.Text = "Pen up";
            // 
            // label23
            // 
            this.label23.AutoSize = true;
            this.label23.Location = new System.Drawing.Point(18, 279);
            this.label23.Name = "label23";
            this.label23.Size = new System.Drawing.Size(69, 13);
            this.label23.TabIndex = 41;
            this.label23.Text = "Line Spacing";
            // 
            // label_mode_down
            // 
            this.label_mode_down.AutoSize = true;
            this.label_mode_down.Location = new System.Drawing.Point(18, 173);
            this.label_mode_down.Name = "label_mode_down";
            this.label_mode_down.Size = new System.Drawing.Size(55, 13);
            this.label_mode_down.TabIndex = 13;
            this.label_mode_down.Text = "Pen down";
            // 
            // penup
            // 
            this.penup.Location = new System.Drawing.Point(102, 147);
            this.penup.Name = "penup";
            this.penup.Size = new System.Drawing.Size(96, 20);
            this.penup.TabIndex = 14;
            // 
            // label18
            // 
            this.label18.AutoSize = true;
            this.label18.Location = new System.Drawing.Point(170, 118);
            this.label18.Name = "label18";
            this.label18.Size = new System.Drawing.Size(23, 13);
            this.label18.TabIndex = 38;
            this.label18.Text = "mm";
            // 
            // pendown
            // 
            this.pendown.Location = new System.Drawing.Point(102, 170);
            this.pendown.Name = "pendown";
            this.pendown.Size = new System.Drawing.Size(96, 20);
            this.pendown.TabIndex = 15;
            // 
            // label19
            // 
            this.label19.AutoSize = true;
            this.label19.Location = new System.Drawing.Point(170, 95);
            this.label19.Name = "label19";
            this.label19.Size = new System.Drawing.Size(23, 13);
            this.label19.TabIndex = 37;
            this.label19.Text = "mm";
            // 
            // label_mode_up_text
            // 
            this.label_mode_up_text.AutoSize = true;
            this.label_mode_up_text.Location = new System.Drawing.Point(202, 150);
            this.label_mode_up_text.Name = "label_mode_up_text";
            this.label_mode_up_text.Size = new System.Drawing.Size(27, 13);
            this.label_mode_up_text.TabIndex = 16;
            this.label_mode_up_text.Text = "cmd";
            // 
            // offsety
            // 
            this.offsety.Location = new System.Drawing.Point(102, 115);
            this.offsety.Name = "offsety";
            this.offsety.Size = new System.Drawing.Size(62, 20);
            this.offsety.TabIndex = 36;
            // 
            // label_mode_down_text
            // 
            this.label_mode_down_text.AutoSize = true;
            this.label_mode_down_text.Location = new System.Drawing.Point(202, 173);
            this.label_mode_down_text.Name = "label_mode_down_text";
            this.label_mode_down_text.Size = new System.Drawing.Size(27, 13);
            this.label_mode_down_text.TabIndex = 17;
            this.label_mode_down_text.Text = "cmd";
            // 
            // offsetx
            // 
            this.offsetx.Location = new System.Drawing.Point(102, 92);
            this.offsetx.Name = "offsetx";
            this.offsetx.Size = new System.Drawing.Size(62, 20);
            this.offsetx.TabIndex = 35;
            // 
            // button2
            // 
            this.button2.Location = new System.Drawing.Point(14, 384);
            this.button2.Name = "button2";
            this.button2.Size = new System.Drawing.Size(222, 34);
            this.button2.TabIndex = 18;
            this.button2.Text = "Generate GCode";
            this.button2.UseVisualStyleBackColor = true;
            this.button2.Click += new System.EventHandler(this.button2_Click);
            // 
            // label20
            // 
            this.label20.AutoSize = true;
            this.label20.Location = new System.Drawing.Point(18, 118);
            this.label20.Name = "label20";
            this.label20.Size = new System.Drawing.Size(45, 13);
            this.label20.TabIndex = 34;
            this.label20.Text = "Offset Y";
            // 
            // label15
            // 
            this.label15.AutoSize = true;
            this.label15.Location = new System.Drawing.Point(18, 226);
            this.label15.Name = "label15";
            this.label15.Size = new System.Drawing.Size(71, 13);
            this.label15.TabIndex = 19;
            this.label15.Text = "Travel Speed";
            // 
            // label21
            // 
            this.label21.AutoSize = true;
            this.label21.Location = new System.Drawing.Point(18, 95);
            this.label21.Name = "label21";
            this.label21.Size = new System.Drawing.Size(45, 13);
            this.label21.TabIndex = 33;
            this.label21.Text = "Offset X";
            // 
            // label14
            // 
            this.label14.AutoSize = true;
            this.label14.Location = new System.Drawing.Point(18, 249);
            this.label14.Name = "label14";
            this.label14.Size = new System.Drawing.Size(66, 13);
            this.label14.TabIndex = 20;
            this.label14.Text = "Draw Speed";
            // 
            // tspeed
            // 
            this.tspeed.Location = new System.Drawing.Point(102, 223);
            this.tspeed.Name = "tspeed";
            this.tspeed.Size = new System.Drawing.Size(62, 20);
            this.tspeed.TabIndex = 21;
            // 
            // dspeed
            // 
            this.dspeed.Location = new System.Drawing.Point(102, 246);
            this.dspeed.Name = "dspeed";
            this.dspeed.Size = new System.Drawing.Size(62, 20);
            this.dspeed.TabIndex = 22;
            // 
            // label13
            // 
            this.label13.AutoSize = true;
            this.label13.Location = new System.Drawing.Point(170, 226);
            this.label13.Name = "label13";
            this.label13.Size = new System.Drawing.Size(45, 13);
            this.label13.TabIndex = 23;
            this.label13.Text = "mm/sec";
            // 
            // label12
            // 
            this.label12.AutoSize = true;
            this.label12.Location = new System.Drawing.Point(170, 249);
            this.label12.Name = "label12";
            this.label12.Size = new System.Drawing.Size(45, 13);
            this.label12.TabIndex = 24;
            this.label12.Text = "mm/sec";
            // 
            // dryrun
            // 
            this.dryrun.AutoSize = true;
            this.dryrun.Location = new System.Drawing.Point(102, 354);
            this.dryrun.Name = "dryrun";
            this.dryrun.Size = new System.Drawing.Size(110, 17);
            this.dryrun.TabIndex = 25;
            this.dryrun.Text = "(pen is always up)";
            this.dryrun.UseVisualStyleBackColor = true;
            // 
            // label16
            // 
            this.label16.AutoSize = true;
            this.label16.Location = new System.Drawing.Point(18, 329);
            this.label16.Name = "label16";
            this.label16.Size = new System.Drawing.Size(30, 13);
            this.label16.TabIndex = 27;
            this.label16.Text = "Axes";
            // 
            // label22
            // 
            this.label22.AutoSize = true;
            this.label22.Font = new System.Drawing.Font("Microsoft Sans Serif", 8.25F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label22.Location = new System.Drawing.Point(12, 364);
            this.label22.Name = "label22";
            this.label22.Size = new System.Drawing.Size(74, 13);
            this.label22.TabIndex = 40;
            this.label22.Text = "Scale guide";
            // 
            // fontscale_value
            // 
            this.fontscale_value.Location = new System.Drawing.Point(315, 348);
            this.fontscale_value.Name = "fontscale_value";
            this.fontscale_value.Size = new System.Drawing.Size(37, 13);
            this.fontscale_value.TabIndex = 32;
            this.fontscale_value.Text = "0";
            this.fontscale_value.TextAlign = System.Drawing.ContentAlignment.TopRight;
            this.fontscale_value.Visible = false;
            this.fontscale_value.DoubleClick += new System.EventHandler(this.fontscale_value_DoubleClick);
            // 
            // trackBar1
            // 
            this.trackBar1.LargeChange = 50;
            this.trackBar1.Location = new System.Drawing.Point(69, 316);
            this.trackBar1.Maximum = 200;
            this.trackBar1.Minimum = 2;
            this.trackBar1.Name = "trackBar1";
            this.trackBar1.RightToLeftLayout = true;
            this.trackBar1.Size = new System.Drawing.Size(253, 45);
            this.trackBar1.SmallChange = 20;
            this.trackBar1.TabIndex = 31;
            this.trackBar1.TickFrequency = 50;
            this.trackBar1.Value = 24;
            this.trackBar1.Scroll += new System.EventHandler(this.trackBar1_Scroll);
            // 
            // label17
            // 
            this.label17.AutoSize = true;
            this.label17.Location = new System.Drawing.Point(12, 322);
            this.label17.Name = "label17";
            this.label17.Size = new System.Drawing.Size(51, 13);
            this.label17.TabIndex = 30;
            this.label17.Text = "Font Size";
            // 
            // pb_preview
            // 
            this.pb_preview.BackColor = System.Drawing.Color.White;
            this.pb_preview.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.pb_preview.Location = new System.Drawing.Point(427, 28);
            this.pb_preview.Name = "pb_preview";
            this.pb_preview.Size = new System.Drawing.Size(420, 420);
            this.pb_preview.TabIndex = 4;
            this.pb_preview.TabStop = false;
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Font = new System.Drawing.Font("Microsoft Sans Serif", 9.75F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(0)));
            this.label2.Location = new System.Drawing.Point(424, 12);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(56, 16);
            this.label2.TabIndex = 3;
            this.label2.Text = "Preview";
            // 
            // statusStrip1
            // 
            this.statusStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] {
            this.toolStripStatusLabel1,
            this.toolStripStatusLabel3,
            this.toolStripStatusLabel2,
            this.toolStripStatusLabel4});
            this.statusStrip1.Location = new System.Drawing.Point(0, 544);
            this.statusStrip1.Name = "statusStrip1";
            this.statusStrip1.Size = new System.Drawing.Size(1120, 22);
            this.statusStrip1.SizingGrip = false;
            this.statusStrip1.TabIndex = 5;
            this.statusStrip1.Text = "statusStrip1";
            // 
            // toolStripStatusLabel1
            // 
            this.toolStripStatusLabel1.AutoSize = false;
            this.toolStripStatusLabel1.Name = "toolStripStatusLabel1";
            this.toolStripStatusLabel1.Size = new System.Drawing.Size(240, 17);
            this.toolStripStatusLabel1.Text = "No fonts loaded";
            this.toolStripStatusLabel1.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // toolStripStatusLabel3
            // 
            this.toolStripStatusLabel3.Name = "toolStripStatusLabel3";
            this.toolStripStatusLabel3.Size = new System.Drawing.Size(0, 17);
            // 
            // toolStripStatusLabel2
            // 
            this.toolStripStatusLabel2.AutoSize = false;
            this.toolStripStatusLabel2.Name = "toolStripStatusLabel2";
            this.toolStripStatusLabel2.Size = new System.Drawing.Size(170, 17);
            this.toolStripStatusLabel2.Text = "No fonts loaded";
            this.toolStripStatusLabel2.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // toolStripStatusLabel4
            // 
            this.toolStripStatusLabel4.Name = "toolStripStatusLabel4";
            this.toolStripStatusLabel4.Size = new System.Drawing.Size(695, 17);
            this.toolStripStatusLabel4.Spring = true;
            this.toolStripStatusLabel4.Text = "GRBL Pen Plotter (machine defaults unverified - run Dry run first)";
            this.toolStripStatusLabel4.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // Form1
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1120, 566);
            this.Controls.Add(this.statusStrip1);
            this.Controls.Add(this.panel2);
            this.Controls.Add(this.toolStrip1);
            this.Controls.Add(this.menuStrip1);
            this.Icon = ((System.Drawing.Icon)(resources.GetObject("$this.Icon")));
            this.MainMenuStrip = this.menuStrip1;
            this.MinimumSize = new System.Drawing.Size(960, 560);
            this.Name = "Form1";
            this.Text = "3DWriter (GRBL Pen Plotter)";
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.Form1_FormClosing);
            this.Load += new System.EventHandler(this.Form1_Load);
            this.Shown += new System.EventHandler(this.Form1_Shown);
            this.menuStrip1.ResumeLayout(false);
            this.menuStrip1.PerformLayout();
            this.toolStrip1.ResumeLayout(false);
            this.toolStrip1.PerformLayout();
            this.panel2.ResumeLayout(false);
            this.panel2.PerformLayout();
            this.panel1.ResumeLayout(false);
            this.panel1.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.trackBar1)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.pb_preview)).EndInit();
            this.statusStrip1.ResumeLayout(false);
            this.statusStrip1.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.MenuStrip menuStrip1;
        private System.Windows.Forms.ToolStripMenuItem fileToolStripMenuItem;
        private System.Windows.Forms.ToolStripSeparator toolStripMenuItem1;
        private System.Windows.Forms.ToolStripMenuItem exitToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem settingsToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem machineProfileToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem toolsToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem simulateGCodeToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem calibrationPageToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem aboutToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem aboutToolStripMenuItem1;
        private System.Windows.Forms.ToolStrip toolStrip1;
        private System.Windows.Forms.ToolStripLabel toolStripLabel1;
        private System.Windows.Forms.ToolStripComboBox FontComboBox;
        private System.Windows.Forms.ToolStripButton toolStripButton1;
        private System.Windows.Forms.Button button1;
        private System.Windows.Forms.TextBox tb_input;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.Panel panel2;
        private System.Windows.Forms.Button button2;
        private System.Windows.Forms.Label label_mode_down_text;
        private System.Windows.Forms.Label label_mode_up_text;
        private System.Windows.Forms.TextBox pendown;
        private System.Windows.Forms.TextBox penup;
        private System.Windows.Forms.Label label_mode_down;
        private System.Windows.Forms.Label label_mode_up;
        private System.Windows.Forms.Label label7;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.TextBox beddepth;
        private System.Windows.Forms.TextBox bedwidth;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.PictureBox pb_preview;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.CheckBox dryrun;
        private System.Windows.Forms.Label label12;
        private System.Windows.Forms.Label label13;
        private System.Windows.Forms.TextBox dspeed;
        private System.Windows.Forms.TextBox tspeed;
        private System.Windows.Forms.Label label14;
        private System.Windows.Forms.Label label15;
        private System.Windows.Forms.Label fontscale_value;
        private System.Windows.Forms.TrackBar trackBar1;
        private System.Windows.Forms.Label label17;
        private System.Windows.Forms.Label label18;
        private System.Windows.Forms.Label label19;
        private System.Windows.Forms.TextBox offsety;
        private System.Windows.Forms.TextBox offsetx;
        private System.Windows.Forms.Label label20;
        private System.Windows.Forms.Label label21;
        private System.Windows.Forms.Label label22;
        private System.Windows.Forms.TextBox lspacing;
        private System.Windows.Forms.Label label23;
        private System.Windows.Forms.Label label25;
        private System.Windows.Forms.TextBox letspacing;
        private System.Windows.Forms.Label label24;
        private System.Windows.Forms.Label label16;
        private System.Windows.Forms.Label label27;
        private System.Windows.Forms.Label label26;
        private System.Windows.Forms.ToolStripSeparator toolStripSeparator1;
        private System.Windows.Forms.ToolStripButton toolStripButton2;
        private System.Windows.Forms.StatusStrip statusStrip1;
        private System.Windows.Forms.ToolStripStatusLabel toolStripStatusLabel1;
        private System.Windows.Forms.ToolStripStatusLabel toolStripStatusLabel2;
        private System.Windows.Forms.Panel panel1;
        private System.Windows.Forms.Label label30;
        private System.Windows.Forms.Label label29;
        private System.Windows.Forms.Label label28;
        private System.Windows.Forms.ToolStripStatusLabel toolStripStatusLabel3;
        private System.Windows.Forms.ToolStripMenuItem resetDefaultsToolStripMenuItem;
        private System.Windows.Forms.RadioButton preview_mag4;
        private System.Windows.Forms.RadioButton preview_mag2;
        private System.Windows.Forms.RadioButton preview_mag1;
        private System.Windows.Forms.ToolStripStatusLabel toolStripStatusLabel4;
        private System.Windows.Forms.ToolStripMenuItem editorToolStripMenuItem;
        private System.Windows.Forms.Label label34;
        private System.Windows.Forms.Label lbl_font_height;
        private System.Windows.Forms.Button btnCalibration;
        private System.Windows.Forms.Button btnSimulate;
        private System.Windows.Forms.Button btnMachineProfile;
        private System.Windows.Forms.CheckBox chkSwapXY;
        private System.Windows.Forms.CheckBox chkInvertY;
        private System.Windows.Forms.CheckBox chkInvertX;
        private System.Windows.Forms.Label labelPenWaitUnit;
        private System.Windows.Forms.TextBox penwait;
        private System.Windows.Forms.Label labelPenWait;
    }
}
