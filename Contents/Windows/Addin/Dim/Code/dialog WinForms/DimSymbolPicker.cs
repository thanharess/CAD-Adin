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
        public string Prefix
        {
            get => txtPrefix.Text;
            set => txtPrefix.Text = value ?? "";
        }

        public string Suffix
        {
            get => txtSuffix.Text;
            set => txtSuffix.Text = value ?? "";
        }

        private RadioButton rbPrefix, rbSuffix, rbBoth;
        private TextBox txtPrefix, txtSuffix, txtCustom;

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
            ("dày",    " dày"),
            ("dài",    " dài"),
            ("ĐK",     "%%c"),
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

            // ─── Preview prefix/suffix + Nút X xóa nhanh ────────
            var lblP = new Label { Text = "Prefix:", Location = new Point(15, 312), Size = new Size(50, 20) };
            txtPrefix = new TextBox { Location = new Point(70, 309), Size = new Size(300, 24) };
            var btnClearPrefix = new Button
            {
                Text = "X",
                Location = new Point(375, 308),
                Size = new Size(30, 25),
            };
            btnClearPrefix.Click += (s, e) =>
            {
                txtPrefix.Text = "";
                txtPrefix.Focus();
            };

            var lblS = new Label { Text = "Suffix:", Location = new Point(15, 344), Size = new Size(50, 20) };
            txtSuffix = new TextBox { Location = new Point(70, 341), Size = new Size(300, 24) };
            var btnClearSuffix = new Button
            {
                Text = "X",
                Location = new Point(375, 340),
                Size = new Size(30, 25),
            };
            btnClearSuffix.Click += (s, e) =>
            {
                txtSuffix.Text = "";
                txtSuffix.Focus();
            };

            var lblHint = new Label
            {
                Text = "Gợi ý: %%c=Ø, %%d=°, %%p=±, \\P=xuống dòng",
                Location = new Point(15, 373),
                Size = new Size(380, 20),
                ForeColor = Color.Gray,
                Font = new Font("Segoe UI", 8F, FontStyle.Italic),
            };

            // ─── Các nút hành động ──────────────────────────────
            var btnSelectMore = new Button
            {
                Text = "Chọn DIM mới",
                Location = new Point(15, 405),
                Size = new Size(120, 32),
                DialogResult = DialogResult.Retry,
            };

            var btnViewHighlight = new Button
            {
                Text = "Xem Highlight",
                Location = new Point(140, 405),
                Size = new Size(105, 32),
                DialogResult = DialogResult.Abort,
            };

            var btnOK = new Button
            {
                Text = "OK",
                Location = new Point(250, 405),
                Size = new Size(75, 32),
                DialogResult = DialogResult.OK,
            };
            var btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(330, 405),
                Size = new Size(75, 32),
                DialogResult = DialogResult.Cancel,
            };

            // Chỉ kiểm tra rỗng khi bấm OK (Chọn DIM mới & Xem Highlight vẫn bấm được tự do)
            btnOK.Click += (s, e) =>
            {
                if (string.IsNullOrEmpty(Prefix) && string.IsNullOrEmpty(Suffix))
                {
                    MessageBox.Show("Chưa có prefix/suffix nào.\nNhập hoặc chọn một ký hiệu trước khi bấm OK.",
                        "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    DialogResult = DialogResult.None;
                }
            };

            Controls.AddRange(new Control[]
            {
                gbSymbols,
                lblCustom, txtCustom, btnFillCustom,
                gbPos,
                lblP, txtPrefix, btnClearPrefix,
                lblS, txtSuffix, btnClearSuffix,
                lblHint, btnSelectMore, btnViewHighlight, btnOK, btnCancel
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