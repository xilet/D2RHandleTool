using System;
using System.Drawing;
using System.Windows.Forms;

partial class MainForm
{
    private DataGridView _grid;
    private Button _btnRefresh;
    private Button _btnStart;
    private Button _btnKill;
    private Button _btnCloseDetect;
    private Button _btnKillAll;
    private Button _btnKillFirefox;
    private Button _btnConfig;
    private Label _lblHint;

    private void InitializeComponent()
    {
        this.Text = "D2R 目录管理器";
        this.StartPosition = FormStartPosition.CenterScreen;
        this.Size = new Size(820, 460);

        _grid = new DataGridView
        {
            Dock = DockStyle.Top,
            Height = 260,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false
        };

        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "目录", Name = "colDir", FillWeight = 260 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "标题", Name = "colTitle", FillWeight = 140 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "PID", Name = "colPid", Width = 70, FillWeight = 50 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "状态", Name = "colStatus", Width = 80, FillWeight = 80 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "检测", Name = "colDetect", Width = 100, FillWeight = 80 });
        _grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "操作", Name = "colAction", Text = "启动", UseColumnTextForButtonValue = false });
        _grid.CellContentClick += Grid_CellContentClick;
        this.Controls.Add(_grid);

        var buttonsPanel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            Dock = DockStyle.Bottom,
            Height = 56,
            Padding = new Padding(8),
            WrapContents = false,
            AutoScroll = true
        };

        _btnRefresh = new Button { Text = "刷新", Width = 76 };
        _btnStart = new Button { Text = "启动", Width = 76 };
        _btnKill = new Button { Text = "结束", Width = 76 };
        _btnCloseDetect = new Button { Text = "关闭检测", Width = 82 };
        _btnKillAll = new Button { Text = "结束全部", Width = 88 };
        _btnKillFirefox = new Button { Text = "结束Firefox", Width = 96 };
        _btnConfig = new Button { Text = "配置", Width = 76 };

        _btnRefresh.Click += this.BtnRefresh_Click;
        _btnStart.Click += this.BtnStart_Click;
        _btnKill.Click += this.BtnKill_Click;
        _btnCloseDetect.Click += this.BtnCloseDetect_Click;
        _btnKillAll.Click += this.BtnKillAll_Click;
        _btnKillFirefox.Click += this.BtnKillFirefox_Click;
        _btnConfig.Click += this.BtnConfig_Click;

        buttonsPanel.Controls.AddRange(new Control[]
        {
            _btnRefresh, _btnStart, _btnKill, _btnCloseDetect, _btnKillAll, _btnKillFirefox, _btnConfig
        });

        var hintPanel = new Panel { Dock = DockStyle.Bottom, Height = 26, Padding = new Padding(8) };
        _lblHint = new Label { AutoSize = true, Text = string.Empty, ForeColor = Color.DarkOrange, Dock = DockStyle.Fill };
        hintPanel.Controls.Add(_lblHint);

        this.Controls.Add(hintPanel);
        this.Controls.Add(buttonsPanel);
    }
}


