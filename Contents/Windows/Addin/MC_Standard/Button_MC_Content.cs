using CADAddin.Common;
using CADAddin.Framework;
using Autodesk.Windows;
using Autodesk.AutoCAD.ApplicationServices;

namespace CADAddin.MC_Standard
{
    public static class Button_MC_Content
    {
        // ═══════════════════════════════════════════════════════════
        // ICON — ĐỔI TẠI ĐÂY
        // ═══════════════════════════════════════════════════════════
        private const string ICON_SMALL = "A1.png";   // 16×16 cho item con
        private const string ICON_LARGE = "A2.png";   // 32×32 cho nút DropDown cha

        // ═══════════════════════════════════════════════════════════
        // HÀM GỌI LỆNH
        // ═══════════════════════════════════════════════════════════
        private static void RunCommand(string commandName)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            doc.SendStringToExecute(commandName + " ", true, false, false);
        }

        // ═══════════════════════════════════════════════════════════
        // DROPDOWN 1: FRAME TOOL — Công cụ thanh Frame (Mechanical)
        // ═══════════════════════════════════════════════════════════

        [RibbonDropDown("Tool CAD", "MC Standard", "Frame Tool",
            ToolTip = "Công cụ thanh Frame Mechanical\nLệnh: DONG_BO_SIZE_STDPART",
            Size = RibbonItemSize.Standard,
            Icon = ICON_SMALL,
            LargeIcon = ICON_LARGE,
             RowsPerColumn = 3,
            Order = 1)]
        public static void FrameToolDD()
        {
            RunCommand("DONG_BO_SIZE_STDPART");
        }

        [RibbonDropItem("Frame Tool", "Replace Frame Size",
            ToolTip = "Chọn thanh frame gốc rồi chọn các thanh còn lại\n" +
                      "để thay đổi kích thước thanh theo thanh gốc (giữ nguyên chiều dài)\n" +
                      "Lệnh: DONG_BO_SIZE_STDPART",
            Icon = ICON_SMALL, Order = 1)]
        public static void Frame_DONG_BO_SIZE_STDPART()
        {
            RunCommand("DONG_BO_SIZE_STDPART");
        }

        // ═══════════════════════════════════════════════════════════
        // DROPDOWN 2: FRAME INFO — Xem thông tin thanh Frame
        // ═══════════════════════════════════════════════════════════

        [RibbonDropDown("Tool CAD", "MC Standard", "Frame Info",
            ToolTip = "Xem thông tin thanh Frame\nLệnh: DUMP_STDPART",
            Size = RibbonItemSize.Standard,
            Icon = ICON_SMALL,
            LargeIcon = ICON_LARGE,
             RowsPerColumn = 3,
            Order = 2)]
        public static void FrameInfoDD()
        {
            RunCommand("DUMP_STDPART");
        }

        [RibbonDropItem("Frame Info", "Frame Info",
            ToolTip = "Xem thông tin chi tiết thanh frame đang chọn\nLệnh: DUMP_STDPART",
            Icon = ICON_SMALL, Order = 1)]
        public static void Info_DUMP_STDPART()
        {
            RunCommand("DUMP_STDPART");
        }

        [RibbonDropItem("Frame Info", "Frame Highlight",
            ToolTip = "Highlight tất cả thanh frame cùng loại\nLệnh: DUMP_STDPART",
            Icon = ICON_SMALL, Order = 2)]
        public static void Info_FRAMEHIGHLIGHT()
        {
            RunCommand("DUMP_STDPART");
        }

        // ═══════════════════════════════════════════════════════════
        // DROPDOWN 3: FRAME TOOLS — Công cụ khác cho thanh Frame
        // ═══════════════════════════════════════════════════════════

        [RibbonDropDown("Tool CAD", "MC Standard", "Frame Tools",
            ToolTip = "Công cụ khác cho thanh Frame\nLệnh: FRAMECHANGELENGTH",
            Size = RibbonItemSize.Standard,
            Icon = ICON_SMALL,
            LargeIcon = ICON_LARGE,
             RowsPerColumn = 3,
            Order = 3)]
        public static void FrameToolsDD()
        {
            RunCommand("FRAMECHANGELENGTH");
        }

        [RibbonDropItem("Frame Tools", "Change Frame Length",
            ToolTip = "Thay đổi chiều dài thanh frame (giữ nguyên style)\nLệnh: FRAMECHANGELENGTH",
            Icon = ICON_SMALL, Order = 1)]
        public static void Tools_FRAMECHANGELENGTH()
        {
            RunCommand("FRAMECHANGELENGTH");
        }

        [RibbonDropItem("Frame Tools", "Copy Frame Style",
            ToolTip = "Sao chép style từ thanh gốc sang các thanh khác\nLệnh: FRAMECOPYSTYLE",
            Icon = ICON_SMALL, Order = 2)]
        public static void Tools_FRAMECOPYSTYLE()
        {
            RunCommand("FRAMECOPYSTYLE");
        }
    }
}