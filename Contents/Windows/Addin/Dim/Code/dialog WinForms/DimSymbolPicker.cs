using System;
using System.Drawing;
using System.Windows.Forms;

namespace CADAddin.Dim
{
    /// <summary>
    /// Dialog chọn ký hiệu chèn vào DIM.
    /// </summary>
    internal class DimSymbolPicker : Form
    {
        public string Prefix { get; private set; } = "";
        public string Suffix { get; private set; } = "";

        private RadioButton rbPrefix, rbSuffix, rbBoth;
        private TextBox txtPrefix, txtSuffix, txtCustom;

        private void DimSymbolPicker_Load(object sender, EventArgs e)
        {

        }

        private void InitializeComponent()
        {
            this.SuspendLayout();
            // 
            // DimSymbolPicker
            // 
            this.ClientSize = new System.Drawing.Size(284, 261);
            this.Name = "DimSymbolPicker";
            this.Load += new System.EventHandler(this.DimSymbolPicker_Load);
            this.ResumeLayout(false);

        }

        // (Label hiển thị trên nút, Mã chèn thực tế vào AutoCAD)
        private static readonly (string Label, string Code)[] Presets =
     {
    ("Ø",      "%%c"),
    ("R",      "R"),
    ("°",      "%%d"),
    ("±",      "%%p"),
    ("TYP",    " TYP"),
    ("REF",    " REF"),
    ("M",      "M"),
    ("H7",     "H7"),
    ("h7",     "h7"),
    ("(2x)",   " (2x)"),
    ("±0.1",   "%%p0.1"),
    ("□",      "□"),
    ("dày",    " dày"),       // ← thêm mới
    ("dài",    " dài"),       // ← thêm mới
    ("ĐK",     "%%c"),        // ← alias
};

        public DimSymbolPicker()
        {
            Text = "Chọn ký hiệu cho DIM";
            Size = new Size(430, 500);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9F);

            // ─── Group ký hiệu có sẵn ───────────────────────────
            var gbSymbols = new GroupBox
            {
                Text = "Ký hiệu có sẵn (click để điền)",
                Location = new Point(10, 10),
                Size = new Size(398, 165),
            };
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(6),
                AutoScroll = true,
            };
            foreach (var preset in Presets)
            {
                var btn = new Button
                {
                    Text = preset.Label,
                    Size = new Size(84, 34),
                    Tag = preset.Code,
                    Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                    Margin = new Padding(3),
                };
                btn.Click += (s, e) => Fill((string)((Button)s).Tag);
                flow.Controls.Add(btn);
            }
            gbSymbols.Controls.Add(flow);

            // ─── Ô nhập tay ─────────────────────────────────────
            var lblCustom = new Label
            {
                Text = "Tự nhập (VD: L=, %%c, TYP):",
                Location = new Point(15, 185),
                Size = new Size(250, 20),
            };
            txtCustom = new TextBox
            {
                Location = new Point(15, 206),
                Size = new Size(280, 24),
            };
            var btnFillCustom = new Button
            {
                Text = "Điền",
                Location = new Point(305, 205),
                Size = new Size(100, 26),
            };
            btnFillCustom.Click += (s, e) =>
            {
                string code = txtCustom.Text ?? "";
                if (!string.IsNullOrEmpty(code)) Fill(code);
            };

            // ─── Vị trí ─────────────────────────────────────────
            var gbPos = new GroupBox
            {
                Text = "Vị trí",
                Location = new Point(10, 240),
                Size = new Size(398, 60),
            };
            rbPrefix = new RadioButton { Text = "Đầu (Prefix)", Location = new Point(12, 24), Size = new Size(115, 22), Checked = true };
            rbSuffix = new RadioButton { Text = "Đuôi (Suffix)", Location = new Point(135, 24), Size = new Size(115, 22) };
            rbBoth = new RadioButton { Text = "Cả hai", Location = new Point(258, 24), Size = new Size(100, 22) };
            gbPos.Controls.AddRange(new Control[] { rbPrefix, rbSuffix, rbBoth });

            // ─── Preview prefix/suffix ──────────────────────────
            var lblP = new Label { Text = "Prefix:", Location = new Point(15, 312), Size = new Size(50, 20) };
            txtPrefix = new TextBox { Location = new Point(70, 309), Size = new Size(335, 24) };

            var lblS = new Label { Text = "Suffix:", Location = new Point(15, 344), Size = new Size(50, 20) };
            txtSuffix = new TextBox { Location = new Point(70, 341), Size = new Size(335, 24) };

            var lblHint = new Label
            {
                Text = "Gợi ý: %%c=Ø, %%d=°, %%p=±, \\P=xuống dòng",
                Location = new Point(15, 373),
                Size = new Size(380, 20),
                ForeColor = Color.Gray,
                Font = new Font("Segoe UI", 8F, FontStyle.Italic),
            };

            // ─── OK / Cancel ────────────────────────────────────
            var btnOK = new Button
            {
                Text = "OK",
                Location = new Point(230, 410),
                Size = new Size(85, 32),
                DialogResult = DialogResult.OK,
            };
            var btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(320, 410),
                Size = new Size(85, 32),
                DialogResult = DialogResult.Cancel,
            };
            btnOK.Click += (s, e) =>
            {
                Prefix = txtPrefix.Text ?? "";
                Suffix = txtSuffix.Text ?? "";
                if (string.IsNullOrEmpty(Prefix) && string.IsNullOrEmpty(Suffix))
                {
                    MessageBox.Show("Chưa có prefix/suffix nào.\nNhập hoặc chọn một ký hiệu.",
                        "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    DialogResult = DialogResult.None;
                }
            };

            Controls.AddRange(new Control[]
            {
                gbSymbols,
                lblCustom, txtCustom, btnFillCustom,
                gbPos,
                lblP, txtPrefix, lblS, txtSuffix,
                lblHint, btnOK, btnCancel
            });

            AcceptButton = btnOK;
            CancelButton = btnCancel;
        }

        private void Fill(string code)
        {
            if (rbPrefix.Checked) txtPrefix.Text = code;
            else if (rbSuffix.Checked) txtSuffix.Text = code;
            else { txtPrefix.Text = code; txtSuffix.Text = code; }
        }
    }
}