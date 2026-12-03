using System;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using CADAddin.Common;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace CADAddin.Dim
{
    public class DimAddSymbol
    {
        [CommandMethod("DIMADDSYMBOL")]
        public void AddDimSymbol()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ed = doc.Editor;
            var db = doc.Database;

            // 1. Lấy danh sách DIM (ưu tiên preselection)
            SelectionSet sel = GetDims(ed);
            if (sel == null) return;

            // 2. Mở dialog chọn ký hiệu
            string prefix, suffix;
            using (var dlg = new DimSymbolPicker())
            {
                var result = AcApp.ShowModalDialog(dlg);
                if (result != DialogResult.OK)
                {
                    Utils.Print("Hủy lệnh.");
                    return;
                }
                prefix = dlg.Prefix ?? "";
                suffix = dlg.Suffix ?? "";
            }

            if (string.IsNullOrEmpty(prefix) && string.IsNullOrEmpty(suffix))
            {
                Utils.Print("Không có ký hiệu nào được chọn. Hủy.");
                return;
            }

            // 3. Áp dụng
            ApplyPrefixSuffix(ed, db, sel, prefix, suffix);
        }

        // ─── Lấy DIM: implied selection hoặc prompt ────────────────
        private static SelectionSet GetDims(Editor ed)
        {
            var implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
            {
                var dimIds = implied.Value.GetObjectIds()
                    .Where(id => id.ObjectClass.DxfName == "DIMENSION")
                    .ToArray();

                if (dimIds.Length > 0)
                {
                    ed.SetImpliedSelection(new ObjectId[0]);
                    return SelectionSet.FromObjectIds(dimIds);
                }
            }

            var filter = new SelectionFilter(new[]
            {
                new TypedValue((int)DxfCode.Start, "DIMENSION")
            });
            var sel = ed.GetSelection(filter);
            if (sel.Status != PromptStatus.OK)
            {
                Utils.Print("Không có DIM nào được chọn.");
                return null;
            }
            return sel.Value;
        }

        // ─── Áp dụng prefix/suffix ─────────────────────────────────
        internal static void ApplyPrefixSuffix(
            Editor ed, Database db, SelectionSet sel,
            string prefix, string suffix)
        {
            int applied = 0, replaced = 0;

            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (SelectedObject so in sel)
                {
                    if (so == null) continue;
                    var dim = tr.GetObject(so.ObjectId, OpenMode.ForWrite) as Dimension;
                    if (dim == null) continue;

                    string curText = dim.DimensionText ?? "";
                    string newText;

                    if (string.IsNullOrEmpty(curText) || curText == "<>")
                        newText = prefix + "<>" + suffix;
                    else if (curText.Contains("<>"))
                        newText = prefix + curText + suffix;
                    else
                    {
                        newText = prefix + "<>" + suffix;
                        replaced++;
                    }

                    dim.DimensionText = newText;
                    applied++;
                }
                tr.Commit();
            }

            ed.Regen();
            string msg = $"✓ Đã thêm ký hiệu cho {applied} DIM.";
            if (replaced > 0) msg += $" ({replaced} DIM text custom đã bị reset)";
            Utils.Print(msg);
        }
    }
}