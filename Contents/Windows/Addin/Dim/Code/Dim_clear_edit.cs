using System;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using CADAddin.Common;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CADAddin.Dim
{
    public class ClearDimOverrides
    {
        /// <summary>
        /// Reset text của các DIM được chọn về giá trị đo thật (xóa text bị sửa tay).
        /// </summary>
        [CommandMethod("CLEARDIMOVERRIDE")]
        public void ClearOverrides()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc.Editor;
            var db = doc.Database;

            var filter = new SelectionFilter(new[]
            {
                new TypedValue((int)DxfCode.Start, "DIMENSION")
            });

            var sel = ed.GetSelection(filter);
            if (sel.Status != PromptStatus.OK)
            {
                Utils.Print("Không có đối tượng Dimension nào được chọn.");
                return;
            }

            int clearedCount = 0;
            int skippedCount = 0;

            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (SelectedObject so in sel.Value)
                {
                    if (so == null) continue;

                    var dim = tr.GetObject(so.ObjectId, OpenMode.ForWrite) as Dimension;
                    if (dim == null) continue;

                    // Lấy text override hiện tại
                    string curText = dim.DimensionText;

                    // Nếu null / rỗng / "<>" thì DIM đang hiển thị số đo thật → bỏ qua
                    if (string.IsNullOrEmpty(curText) || curText == "<>")
                    {
                        skippedCount++;
                        continue;
                    }

                    // Reset về giá trị đo thật
                    // "" → AutoCAD tự dùng số đo; "<>" cũng tương đương
                    dim.DimensionText = "";

                    clearedCount++;
                }

                tr.Commit();
            }

            ed.Regen();
            Utils.Print($"✓ Đã reset text về số đo thật cho {clearedCount} DIM " +
                        $"(bỏ qua {skippedCount} DIM không có override).");
        }
    }
}