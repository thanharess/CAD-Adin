using CADAddin.Common;
using CADAddin.Framework;
using Autodesk.Windows;
using Autodesk.AutoCAD.ApplicationServices;

namespace CADAddin.Dim
{
    public static class Button_Dim
    {
        // ═══════════════════════════════════════════════════════════
        // ICON
        // ═══════════════════════════════════════════════════════════
        private const string ICON_SMALL = "A1.png";
        private const string ICON_LARGE = "A2.png";

        private static void RunCommand(string commandName)
        {
            var doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            doc.SendStringToExecute(commandName + " ", true, false, false);
        }

        // ═══════════════════════════════════════════════════════════
        // DROPDOWN 1: Dim Create
        // ═══════════════════════════════════════════════════════════

        [RibbonDropDown("Tool CAD", "Dim Tool", "Dim Create",
            ToolTip = "Tạo dim tự động\nLệnh: DIMAUTOPLATES",
            Size = RibbonItemSize.Standard,
            Icon = ICON_SMALL,
            LargeIcon = ICON_LARGE,
            RowsPerColumn = 3,
            Order = 1)]
        public static void DimCreateDD()
        {
            RunCommand("DIMAUTOPLATES");
        }

        [RibbonDropItem("Dim Create", "Auto Dim Polyline",
            ToolTip = "Tự động tạo DIMLINEAR cho từng cạnh LWPOLYLINE\nLệnh: DIMAUTOPLATES",
            Icon = ICON_SMALL, Order = 1)]
        public static void Create_DIMAUTOPLATES()
        {
            RunCommand("DIMAUTOPLATES");
        }

        // ═══════════════════════════════════════════════════════════
        // DROPDOWN 2: Dim Scale
        // ═══════════════════════════════════════════════════════════

        [RibbonDropDown("Tool CAD", "Dim Tool", "Dim Scale",
            ToolTip = "Scale giá trị dim và dimstyle\nLệnh: DIMSCALESYLENEW",
            Size = RibbonItemSize.Standard,
            Icon = ICON_SMALL,
            LargeIcon = ICON_LARGE,
            RowsPerColumn = 3,
            Order = 2)]
        public static void DimScaleDD()
        {
            RunCommand("DIMSCALESYLENEW");
        }

        [RibbonDropItem("Dim Scale", "Tạo Dim Scale",
            ToolTip = "Tạo DimStyle mới bằng cách copy từ style gốc và đổi scale\nLệnh: DIMSCALESYLENEW",
            Icon = ICON_SMALL, Order = 1)]
        public static void Scale_DIMSCALESYLENEW()
        {
            RunCommand("DIMSCALESYLENEW");
        }

        [RibbonDropItem("Dim Scale", "Scale Dim Value Block",
            ToolTip = "Scale giá trị DIM trong block\nLệnh: SCALEDIMVALUEBLOCK",
            Icon = ICON_SMALL, Order = 2)]
        public static void Scale_SCALEDIMVALUEBLOCK()
        {
            RunCommand("SCALEDIMVALUEBLOCK");
        }

        [RibbonDropItem("Dim Scale", "Scale Dim Value",
            ToolTip = "Scale giá trị các DIM được chọn\nLệnh: SCALEDIMVALUE",
            Icon = ICON_SMALL, Order = 3)]
        public static void Scale_SCALEDIMVALUE()
        {
            RunCommand("SCALEDIMVALUE");
        }

        // ═══════════════════════════════════════════════════════════
        // DROPDOWN 3: Dim Edit (2 nút)
        // ═══════════════════════════════════════════════════════════

        [RibbonDropDown("Tool CAD", "Dim Tool", "Dim Edit",
            ToolTip = "Chỉnh sửa dim\nLệnh: DIMCHANGESTYLEWRITE",
            Size = RibbonItemSize.Standard,
            Icon = ICON_SMALL,
            LargeIcon = ICON_LARGE,
            RowsPerColumn = 3,
            Order = 3)]
        public static void DimEditDD()
        {
            RunCommand("DIMCHANGESTYLEWRITE");
        }

        [RibbonDropItem("Dim Edit", "Change Dim Style",
            ToolTip = "Đổi Dim Style cho các DIM được chọn\nLệnh: DIMCHANGESTYLEWRITE",
            Icon = ICON_SMALL, Order = 1)]
        public static void Edit_DIMCHANGESTYLEWRITE()
        {
            RunCommand("DIMCHANGESTYLEWRITE");
        }

        [RibbonDropItem("Dim Edit", "Dim Text Style",
            ToolTip = "Đổi TextStyle cho các DIM được chọn\nLệnh: DimTextStyle",
            Icon = ICON_SMALL, Order = 2)]
        public static void Edit_DimTextStyle()
        {
            RunCommand("DimTextStyle");
        }

        // ═══════════════════════════════════════════════════════════
        // DROPDOWN 4: Dim Extra (2 nút)
        // ═══════════════════════════════════════════════════════════

        [RibbonDropDown("Tool CAD", "Dim Tool", "Dim Extra",
            ToolTip = "Tiện ích bổ sung và xóa DIM\nLệnh: CLEARDIMOVERRIDE",
            Size = RibbonItemSize.Standard,
            Icon = ICON_SMALL,
            LargeIcon = ICON_LARGE,
            RowsPerColumn = 3,
            Order = 4)]
        public static void DimExtraDD()
        {
            RunCommand("CLEARDIMOVERRIDE");
        }

        [RibbonDropItem("Dim Extra", "Clear Dim Override",
            ToolTip = "Xóa các thuộc tính ghi đè của DIM, đưa về DimStyle gốc\nLệnh: CLEARDIMOVERRIDE",
            Icon = ICON_SMALL, Order = 1)]
        public static void Extra_ClearDimOverride()
        {
            RunCommand("CLEARDIMOVERRIDE");
        }

        [RibbonDropItem("Dim Extra", "Delete Dim Auto",
            ToolTip = "Xóa DIMENSION\nLệnh: DimDelete",
            Icon = ICON_SMALL, Order = 2)]
        public static void Extra_DimDelete()
        {
            RunCommand("DimDelete");
        }

        // ═══════════════════════════════════════════════════════════
        // DROPDOWN 5: Dim Symbol
        // ═══════════════════════════════════════════════════════════

        [RibbonDropDown("Tool CAD", "Dim Tool", "Dim Symbol",
            ToolTip = "Thêm ký hiệu cho DIM\nLệnh: DIMADDSYMBOL",
            Size = RibbonItemSize.Standard,
            Icon = ICON_SMALL,
            LargeIcon = ICON_LARGE,
            RowsPerColumn = 3,
            Order = 5)]
        public static void DimSymbolDD()
        {
            RunCommand("DIMADDSYMBOL");
        }

        [RibbonDropItem("Dim Symbol", "Add Symbol to Dim",
            ToolTip = "Thêm ký hiệu (Ø, R, °, ±, TYP...) vào DIM được chọn\nLệnh: DIMADDSYMBOL",
            Icon = ICON_SMALL, Order = 1)]
        public static void Symbol_DIMADDSYMBOL()
        {
            RunCommand("DIMADDSYMBOL");
        }
    }
}