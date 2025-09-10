using System;
using System.Windows.Forms;

partial class ConfigForm
{
    private DataGridView _grid;
    private TextBox _txtHandle;
    private Button _btnBrowseHandle;
    private Button _btnSave;
    private ProgressBar _progress;

    private void InitializeComponent()
    {
        this.Text = "配置编辑";
        this.StartPosition = FormStartPosition.CenterParent;
        this.Width = 800;
        this.Height = 520;

        _grid = new DataGridView
        {
            Dock = DockStyle.Top,
            Height = 8 * 22 + 28,
            AllowUserToAddRows = true,
            AllowUserToDeleteRows = true,
            ReadOnly = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false
        };
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "目录", Name = "colDir" });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "自定义标题", Name = "colTitle" });
        _grid.CellDoubleClick += Grid_CellDoubleClick;
        this.Controls.Add(_grid);

        var right = new Panel { Dock = DockStyle.Bottom, Padding = new Padding(8), Height = 180 };
        this.Controls.Add(right);

        var lbl2 = new Label { Text = "handle64.exe 路径(可选):", AutoSize = true, Top = 8, Left = 8 };
        right.Controls.Add(lbl2);
        _txtHandle = new TextBox { Top = 26, Left = 8, Width = 560, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        right.Controls.Add(_txtHandle);
        _btnBrowseHandle = new Button { Text = "浏览...", Top = 24, Left = 580, Width = 80, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        _btnBrowseHandle.Click += BtnBrowseHandle_Click;
        right.Controls.Add(_btnBrowseHandle);

        _btnSave = new Button { Text = "保存", Top = 24, Left = 680, Width = 90, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        _btnSave.Click += BtnSave_Click;
        right.Controls.Add(_btnSave);

        var lblProg = new Label { Text = "进度:", AutoSize = true, Top = 64, Left = 8 };
        right.Controls.Add(lblProg);
        _progress = new ProgressBar { Top = 62, Left = 60, Width = 708, Height = 20, Style = ProgressBarStyle.Continuous, Minimum = 0, Maximum = 100, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        right.Controls.Add(_progress);

        this.Load += ConfigForm_Load;
    }
}


