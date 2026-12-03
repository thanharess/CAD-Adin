using CADAddin.Common;
using CADAddin.Framework;
using Autodesk.Windows;
using Autodesk.AutoCAD.ApplicationServices;

namespace CADAddin.Draw
{
    public static class Button_Draw
    {
        // ===== Hàm gọi lệnh C# có sẵn =====
        private static void RunCommand(string commandName)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            // Gọi lệnh đúng tên CommandMethod
            doc.SendStringToExecute(commandName + " ", true, false, false);
        }

        // =====================================================
        // CÁC NÚT GỌI LỆNH CÓ SẴN
        // =====================================================

        [RibbonButton("Tool CAD", "Draw Tool", "Scale line",
            ToolTip = "Scale mật độ chiều dài line\nLệnh: ScaleLine",
            Size = RibbonItemSize.Standard,
            Icon = "A1.png",
            NewRow = true,
            Order = 2)]
        public static void ScaleLine()
        {
            RunCommand("ScaleLine");
        }

        [RibbonButton("Tool CAD", "Draw Tool", "Chuyển cung,rectange bằng nhau",
            ToolTip = "Thay đổi kích thước các đối tượng bằng nhau theo đối tượng mẫu giống hình dạng\nLệnh: Equalize",
            Size = RibbonItemSize.Standard,
            Icon = "A1.png",
            NewRow = true,
            Order = 2)]
        public static void Equalize()
        {
            RunCommand("Equalize");
        }
    }
}