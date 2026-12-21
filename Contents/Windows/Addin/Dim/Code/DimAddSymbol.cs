using System;
using System.Collections.Generic;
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
        // Lưu lại giá trị lần chạy trước trong phiên AutoCAD
        private static string _lastPrefix = "";
        private static string _lastSuffix = "";

        // Lưu DYNMODE gốc để khôi phục sau khi chạy lệnh
        private static object _savedDynMode = null;

        private static void DisableDynamicInput()
        {
            try
            {
                if (_savedDynMode == null)
                    _savedDynMode = AcApp.GetSystemVariable("DYNMODE");

                AcApp.SetSystemVariable("DYNMODE", 0);
            }
            catch { }
        }

        private static void RestoreDynamicInput()
        {
            try
            {
                if (_savedDynMode != null)
                {
                    AcApp.SetSystemVariable("DYNMODE", _savedDynMode);
                    _savedDynMode = null;
                }
            }
            catch { }
        }

        [CommandMethod("DIMADDSYMBOL", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void AddDimSymbol()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            var ed = doc.Editor;
            var db = doc.Database;
            var selectedIds = new HashSet<ObjectId>();

            // Tắt Dynamic Input trong suốt lệnh để tránh tooltip đen bị treo khi mở form
            DisableDynamicInput();

            try
            {
                // 1. Lấy DIM lần đầu (ưu tiên preselection)
                var firstIds = GetDimIds(ed, db, allowImplied: true);
                if (firstIds == null || firstIds.Count == 0)
                {
                    Utils.Print("Không có DIM nào được chọn.");
                    return;
                }

                foreach (var id in firstIds)
                    selectedIds.Add(id);

                string currentPrefix = _lastPrefix ?? "";
                string currentSuffix = _lastSuffix ?? "";

                while (true)
                {
                    DialogResult result;

                    // Highlight sẵn các DIM đã chọn để thấy ngay cả khi đang mở bảng
                    SetHighlight(db, selectedIds, true);
                    ed.UpdateScreen();

                    using (var dlg = new DimSymbolPicker())
                    {
                        dlg.Prefix = currentPrefix;
                        dlg.Suffix = currentSuffix;
                        dlg.Text = $"Chọn ký hiệu cho DIM (Đã chọn: {selectedIds.Count} DIM)";

                        result = AcApp.ShowModalDialog(dlg);

                        currentPrefix = dlg.Prefix ?? "";
                        currentSuffix = dlg.Suffix ?? "";
                    }

                    // 2. Bấm "Xem Highlight": tạm đóng bảng để pan/zoom xem các DIM đang chọn
                    if (result == DialogResult.Abort)
                    {
                        try
                        {
                            SetHighlight(db, selectedIds, true);
                            ed.UpdateScreen();

                            ed.WriteMessage($"\nĐang highlight {selectedIds.Count} DIM. Bạn có thể Pan/Zoom để xem.");
                            ed.WriteMessage("\nNhấn Enter / ESC hoặc click chuột để quay lại bảng chọn ký hiệu...");

                            var ppo = new PromptPointOptions("\nQuay lại bảng chọn: ")
                            {
                                AllowNone = true,
                                AllowArbitraryInput = false
                            };
                            ed.GetPoint(ppo); // Trong lúc chờ vẫn pan/zoom chuột thoải mái
                        }
                        finally
                        {
                            SetHighlight(db, selectedIds, false);
                            ed.UpdateScreen();
                        }

                        continue; // Mở lại bảng với dữ liệu đã nhập
                    }

                    // 3. Bấm "Chọn DIM mới"
                    if (result == DialogResult.Retry)
                    {
                        SetHighlight(db, selectedIds, true);
                        try
                        {
                            ed.WriteMessage($"\nĐang giữ {selectedIds.Count} DIM (đã highlight). Quét chọn thêm DIM mới (ESC/Enter để quay lại): ");
                            var moreIds = GetDimIds(ed, db, allowImplied: false);
                            if (moreIds != null && moreIds.Count > 0)
                            {
                                int added = 0;
                                foreach (var id in moreIds)
                                {
                                    if (selectedIds.Add(id))
                                        added++;
                                }
                                ed.WriteMessage($"\nĐã thêm {added} DIM mới. Tổng: {selectedIds.Count} DIM.");
                            }
                        }
                        finally
                        {
                            SetHighlight(db, selectedIds, false);
                            ed.UpdateScreen();
                        }

                        continue;
                    }

                    // 4. Bấm OK
                    if (result == DialogResult.OK)
                    {
                        if (string.IsNullOrEmpty(currentPrefix) && string.IsNullOrEmpty(currentSuffix))
                        {
                            Utils.Print("Không có ký hiệu nào được chọn. Hủy.");
                            return;
                        }

                        _lastPrefix = currentPrefix;
                        _lastSuffix = currentSuffix;

                        ApplyPrefixSuffix(ed, db, selectedIds, currentPrefix, currentSuffix);
                        return;
                    }

                    // 5. Cancel / đóng form
                    Utils.Print("Hủy lệnh.");
                    return;
                }
            }
            catch (System.Exception ex)
            {
                SetHighlight(db, selectedIds, false);
                Utils.Print("Lỗi DIMADDSYMBOL: " + ex.Message);
            }
            finally
            {
                SetHighlight(db, selectedIds, false);
                ed.UpdateScreen();
                RestoreDynamicInput();
            }
        }

        // ─── Lấy danh sách ObjectId DIM hợp lệ trong CurrentSpace ───
        private static List<ObjectId> GetDimIds(Editor ed, Database db, bool allowImplied)
        {
            var resultIds = new List<ObjectId>();

            if (allowImplied)
            {
                var implied = ed.SelectImplied();
                if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
                {
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        foreach (ObjectId id in implied.Value.GetObjectIds())
                        {
                            if (IsValidDimInCurrentSpace(db, tr, id))
                                resultIds.Add(id);
                        }
                        tr.Commit();
                    }

                    if (resultIds.Count > 0)
                    {
                        ed.SetImpliedSelection(new ObjectId[0]);
                        return resultIds;
                    }
                }
            }

            var opts = new PromptSelectionOptions
            {
                MessageForAdding = "\nChọn các đối tượng DIM: ",
                AllowDuplicates = false
            };
            var filter = new SelectionFilter(new[]
            {
                new TypedValue((int)DxfCode.Start, "DIMENSION")
            });

            var sel = ed.GetSelection(opts, filter);
            if (sel.Status != PromptStatus.OK || sel.Value == null || sel.Value.Count == 0)
                return null;

            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in sel.Value.GetObjectIds())
                {
                    if (IsValidDimInCurrentSpace(db, tr, id))
                        resultIds.Add(id);
                }
                tr.Commit();
            }

            return resultIds;
        }

        private static bool IsValidDimInCurrentSpace(Database db, Transaction tr, ObjectId id)
        {
            if (id.IsNull || !id.IsValid || id.IsErased)
                return false;

            if (id.ObjectClass.DxfName != "DIMENSION")
                return false;

            var obj = tr.GetObject(id, OpenMode.ForRead, false);
            return obj != null && obj.OwnerId == db.CurrentSpaceId;
        }

        // ─── Highlight / Unhighlight danh sách DIM đã chọn ───────────
        private static void SetHighlight(Database db, IEnumerable<ObjectId> ids, bool highlight)
        {
            if (ids == null) return;

            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in ids)
                {
                    if (id.IsNull || !id.IsValid || id.IsErased) continue;
                    var ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    if (ent == null) continue;

                    // Luôn Unhighlight trước để tránh chồng highlight
                    ent.Unhighlight();
                    if (highlight)
                        ent.Highlight();
                }
                tr.Commit();
            }
        }

        // ─── Áp dụng prefix/suffix cho toàn bộ DIM đã chọn ─────────
        internal static void ApplyPrefixSuffix(
            Editor ed, Database db, IEnumerable<ObjectId> dimIds,
            string prefix, string suffix)
        {
            if (dimIds == null) return;

            int applied = 0, replaced = 0;

            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (var id in dimIds)
                {
                    if (id.IsNull || !id.IsValid || id.IsErased) continue;
                    var dim = tr.GetObject(id, OpenMode.ForWrite, false) as Dimension;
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