using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using CADAddin.Common;
using WinFont = System.Drawing.Font;

namespace CADAddin.Block
{
    /// <summary>
    /// BLREPLACE – Thay các block ĐÍCH thành block NGUỒN (mẫu).
    ///
    /// Logic:
    ///   • Block NGUỒN  = block mẫu. Không bị thay thế. Chỉ có thể xóa instance mẫu.
    ///   • Block ĐÍCH   = các block sẽ bị thay thành định nghĩa của block nguồn.
    ///
    /// Chức năng giữ nguyên:
    ///   1. Đổi theo list đã chọn (chỉ các instance pick / quét)
    ///   2. Đổi TẤT CẢ block cùng tên với các block đích đã chọn
    ///   3. Chọn 1 block đích từ list (combo) nếu không pick nhiều
    ///   4. Giữ attribute, đổi layer, xóa nguồn…
    /// </summary>
    public class BlockReplace
    {
        // Nhớ cấu hình
        private static string _lastTargetBlock = null;
        private static bool _lastDeleteSource = false;
        private static bool _lastPreserveAttr = true;
        private static bool _lastAllSameName = true;       // chức năng cũ: all cùng tên
        private static bool _lastChangeLayer = false;
        private static string _lastLayerName = null;
        private static bool _lastKeepSourceLayer = true;

        [CommandMethod("BLREPLACE")]
        public void Replace()
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            var ed = doc.Editor;
            var db = doc.Database;

            Utils.Print("Lệnh BLREPLACE – Thay block ĐÍCH thành block NGUỒN (mẫu).");

            // ═══════════════════════════════════════════════════════
            //  Bước 1: Pick BLOCK NGUỒN (mẫu – không bị thay)
            // ═══════════════════════════════════════════════════════
            ObjectId sourceId = ObjectId.Null;
            string sourceBlockName = null;
            string sourceLayer = null;

            if (!PickSourceBlock(ed, db, out sourceId, out sourceBlockName, out sourceLayer))
                return;

            Utils.Print($"🔹 Block NGUỒN (mẫu): {sourceBlockName}  |  Layer: {sourceLayer}");

            // ═══════════════════════════════════════════════════════
            //  Bước 2: Chọn BLOCK ĐÍCH
            //           - Pick / quét nhiều instance
            //           - Hoặc bỏ qua → chọn từ list trên form
            // ═══════════════════════════════════════════════════════
            var pickedTargetIds = new List<ObjectId>();
            var pickedTargetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pickedTargetInfo = new List<(ObjectId Id, string Name, string Layer)>();

            Utils.Print("\n→ Chọn các block ĐÍCH (pick / quét). Enter để bỏ qua hoặc kết thúc:");
            Utils.Print("   (Có thể Enter ngay để chọn từ danh sách trên form)\n");

            var filter = new SelectionFilter(new[]
            {
                new TypedValue((int)DxfCode.Start, "INSERT")
            });

            var pso = new PromptSelectionOptions
            {
                MessageForAdding = "\nChọn block đích [Enter = xong / chọn từ list]: ",
                AllowDuplicates = false
            };

            var psr = ed.GetSelection(pso, filter);
            if (psr.Status == PromptStatus.OK)
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (SelectedObject so in psr.Value)
                    {
                        if (so == null || so.ObjectId.IsNull) continue;
                        if (pickedTargetIds.Contains(so.ObjectId)) continue;
                        if (so.ObjectId == sourceId) continue;

                        var br = tr.GetObject(so.ObjectId, OpenMode.ForRead) as BlockReference;
                        if (br == null) continue;

                        string name = GetEffectiveBlockName(tr, br);

                        if (string.Equals(name, sourceBlockName, StringComparison.OrdinalIgnoreCase))
                        {
                            Utils.Print($"  ⚠ Bỏ qua '{name}' (trùng tên block nguồn).");
                            continue;
                        }

                        pickedTargetIds.Add(so.ObjectId);
                        pickedTargetNames.Add(name);
                        pickedTargetInfo.Add((so.ObjectId, name, br.Layer));
                        Utils.Print($"  ✔ [{pickedTargetIds.Count}] {name}  (Layer: {br.Layer})");
                    }
                    tr.Commit();
                }
            }

            if (pickedTargetIds.Count > 0)
                Utils.Print($"→ Đã pick {pickedTargetIds.Count} block đích ({pickedTargetNames.Count} tên khác nhau).");
            else
                Utils.Print("→ Chưa pick block đích. Sẽ chọn từ danh sách trên form.");

            // ═══════════════════════════════════════════════════════
            //  Bước 3: Form (giữ chức năng cũ)
            // ═══════════════════════════════════════════════════════
            var blockNames = GetAllBlockNames(db);
            if (blockNames.Count == 0)
            {
                Utils.Print("❌ Bản vẽ chưa có block nào.");
                return;
            }

            blockNames.RemoveAll(n => string.Equals(n, sourceBlockName, StringComparison.OrdinalIgnoreCase));

            var layerNames = GetAllLayers(db);

            string targetBlockName = pickedTargetNames.Count > 0
                ? pickedTargetNames.First()
                : (_lastTargetBlock ?? (blockNames.Count > 0 ? blockNames[0] : null));

            bool deleteSource = _lastDeleteSource;
            bool preserveAttributes = _lastPreserveAttr;
            bool applyToAllSameName = _lastAllSameName;
            bool changeLayer = _lastChangeLayer;
            string targetLayerName = _lastLayerName;
            bool keepSourceLayer = _lastKeepSourceLayer;
            bool usePickedList = pickedTargetIds.Count > 0;

            while (true)
            {
                bool requestRepickSource = false;
                bool requestAddTargets = false;

                using (var form = new BlockReplaceForm(
                    sourceBlockName,
                    sourceLayer,
                    blockNames,
                    layerNames,
                    targetBlockName,
                    pickedTargetInfo,
                    deleteSource,
                    preserveAttributes,
                    applyToAllSameName,
                    changeLayer,
                    targetLayerName,
                    keepSourceLayer,
                    usePickedList))
                {
                    var dr = AcApp.ShowModalDialog(form);

                    // Đồng bộ list sau khi user có thể đã xóa bớt trên form
                    void SyncFromForm()
                    {
                        pickedTargetInfo = form.RemainingTargetInfo;
                        pickedTargetIds = form.RemainingTargetIds;
                        pickedTargetNames.Clear();
                        foreach (var t in pickedTargetInfo)
                            pickedTargetNames.Add(t.Name);
                        usePickedList = form.UsePickedList && pickedTargetIds.Count > 0;
                    }

                    if (form.RepickSourceRequested)
                    {
                        requestRepickSource = true;
                        SyncFromForm();
                        deleteSource = form.DeleteSource;
                        preserveAttributes = form.PreserveAttributes;
                        applyToAllSameName = form.ApplyToAllSameName;
                        changeLayer = form.ChangeLayer;
                        targetLayerName = form.TargetLayer;
                        keepSourceLayer = form.KeepSourceLayer;
                        targetBlockName = form.TargetBlock;
                    }
                    else if (form.AddTargetsRequested)
                    {
                        requestAddTargets = true;
                        SyncFromForm();
                        deleteSource = form.DeleteSource;
                        preserveAttributes = form.PreserveAttributes;
                        applyToAllSameName = form.ApplyToAllSameName;
                        changeLayer = form.ChangeLayer;
                        targetLayerName = form.TargetLayer;
                        keepSourceLayer = form.KeepSourceLayer;
                        targetBlockName = form.TargetBlock;
                    }
                    else if (dr != DialogResult.OK)
                    {
                        Utils.Print("⏹️ Hủy lệnh.");
                        return;
                    }
                    else
                    {
                        SyncFromForm();
                        targetBlockName = form.TargetBlock;
                        deleteSource = form.DeleteSource;
                        preserveAttributes = form.PreserveAttributes;
                        applyToAllSameName = form.ApplyToAllSameName;
                        changeLayer = form.ChangeLayer;
                        targetLayerName = form.TargetLayer;
                        keepSourceLayer = form.KeepSourceLayer;
                        break;
                    }
                }

                if (requestRepickSource)
                {
                    ObjectId newId;
                    string newName, newLayer;
                    if (PickSourceBlock(ed, db, out newId, out newName, out newLayer))
                    {
                        if (pickedTargetIds.Contains(newId))
                        {
                            int idx = pickedTargetIds.IndexOf(newId);
                            pickedTargetIds.RemoveAt(idx);
                            pickedTargetInfo.RemoveAt(idx);
                        }
                        pickedTargetNames.Clear();
                        foreach (var t in pickedTargetInfo)
                            pickedTargetNames.Add(t.Name);

                        sourceId = newId;
                        sourceBlockName = newName;
                        sourceLayer = newLayer;

                        blockNames = GetAllBlockNames(db);
                        blockNames.RemoveAll(n => string.Equals(n, sourceBlockName, StringComparison.OrdinalIgnoreCase));

                        Utils.Print($"🔹 Block NGUỒN (mới): {sourceBlockName}");
                    }
                    continue;
                }

                if (requestAddTargets)
                {
                    Utils.Print("\n→ Chọn thêm block đích (Enter kết thúc):");
                    var pso2 = new PromptSelectionOptions
                    {
                        MessageForAdding = $"\nChọn thêm (đã có {pickedTargetIds.Count}): ",
                        AllowDuplicates = false
                    };
                    var psr2 = ed.GetSelection(pso2, filter);
                    if (psr2.Status == PromptStatus.OK)
                    {
                        using (var tr = db.TransactionManager.StartTransaction())
                        {
                            foreach (SelectedObject so in psr2.Value)
                            {
                                if (so == null || so.ObjectId.IsNull) continue;
                                if (pickedTargetIds.Contains(so.ObjectId)) continue;
                                if (so.ObjectId == sourceId) continue;

                                var br = tr.GetObject(so.ObjectId, OpenMode.ForRead) as BlockReference;
                                if (br == null) continue;

                                string name = GetEffectiveBlockName(tr, br);
                                if (string.Equals(name, sourceBlockName, StringComparison.OrdinalIgnoreCase))
                                    continue;

                                pickedTargetIds.Add(so.ObjectId);
                                pickedTargetNames.Add(name);
                                pickedTargetInfo.Add((so.ObjectId, name, br.Layer));
                                Utils.Print($"  ✔ [{pickedTargetIds.Count}] {name}");
                            }
                            tr.Commit();
                        }
                    }
                    usePickedList = pickedTargetIds.Count > 0;
                }
            }

            // ═══════════════════════════════════════════════════════
            //  Validate & xác định danh sách instance cần thay
            // ═══════════════════════════════════════════════════════
            var idsToReplace = new List<ObjectId>();
            HashSet<string> namesToReplace;

            if (usePickedList && pickedTargetIds.Count > 0)
            {
                namesToReplace = new HashSet<string>(pickedTargetNames, StringComparer.OrdinalIgnoreCase);

                if (applyToAllSameName)
                {
                    // Chức năng cũ: tất cả instance cùng tên với các tên đã pick
                    idsToReplace = CollectAllInstancesByNames(db, namesToReplace, sourceId);
                    Utils.Print($"→ Áp dụng cho TẤT CẢ block cùng tên với list đã chọn ({idsToReplace.Count} instance).");
                }
                else
                {
                    // Chỉ các instance đã pick
                    idsToReplace = new List<ObjectId>(pickedTargetIds);
                    Utils.Print($"→ Chỉ thay {idsToReplace.Count} block đã chọn trong list.");
                }
            }
            else
            {
                if (string.IsNullOrEmpty(targetBlockName))
                {
                    Utils.Print("❌ Chưa chọn block đích.");
                    return;
                }
                if (string.Equals(targetBlockName, sourceBlockName, StringComparison.OrdinalIgnoreCase))
                {
                    Utils.Print("❌ Block đích trùng tên với block nguồn.");
                    return;
                }

                namesToReplace = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { targetBlockName };

                if (applyToAllSameName)
                {
                    idsToReplace = CollectAllInstancesByNames(db, namesToReplace, sourceId);
                    Utils.Print($"→ Áp dụng cho TẤT CẢ block tên '{targetBlockName}' ({idsToReplace.Count} instance).");
                }
                else
                {
                    idsToReplace = CollectAllInstancesByNames(db, namesToReplace, sourceId);
                    if (idsToReplace.Count > 1)
                        Utils.Print($"→ Không tick 'Tất cả' nhưng không pick instance → vẫn thay {idsToReplace.Count} block tên '{targetBlockName}'.");
                    else
                        Utils.Print($"→ Thay {idsToReplace.Count} block tên '{targetBlockName}'.");
                }
            }

            if (idsToReplace.Count == 0)
            {
                Utils.Print("❌ Không tìm thấy block đích nào để thay.");
                return;
            }

            _lastTargetBlock = targetBlockName;
            _lastDeleteSource = deleteSource;
            _lastPreserveAttr = preserveAttributes;
            _lastAllSameName = applyToAllSameName;
            _lastChangeLayer = changeLayer;
            _lastLayerName = targetLayerName;
            _lastKeepSourceLayer = keepSourceLayer;

            Utils.Print($"🔹 Block NGUỒN: '{sourceBlockName}'  →  thay {idsToReplace.Count} block đích");
            if (changeLayer)
                Utils.Print($"🔹 Layer mới: '{targetLayerName}'");
            else if (keepSourceLayer)
                Utils.Print($"🔹 Layer mới: layer của nguồn ('{sourceLayer}')");
            else
                Utils.Print($"🔹 Layer mới: giữ layer của từng block đích");

            // ═══════════════════════════════════════════════════════
            //  Bước 4: Thực hiện thay thế
            // ═══════════════════════════════════════════════════════
            int success = 0;
            int failed = 0;
            var failedReasons = new List<string>();

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                if (!bt.Has(sourceBlockName))
                {
                    Utils.Print($"❌ Block nguồn '{sourceBlockName}' không tồn tại.");
                    return;
                }
                ObjectId sourceDefId = bt[sourceBlockName];

                foreach (var id in idsToReplace)
                {
                    try
                    {
                        if (id.IsNull || id.IsErased) continue;
                        if (id == sourceId) continue;

                        var oldRef = tr.GetObject(id, OpenMode.ForWrite) as BlockReference;
                        if (oldRef == null) continue;

                        var position = oldRef.Position;
                        var rotation = oldRef.Rotation;
                        var scale = oldRef.ScaleFactors;
                        string oldLayer = oldRef.Layer;
                        int colorIdx = oldRef.ColorIndex;
                        string linetype = oldRef.Linetype;
                        double ltScale = oldRef.LinetypeScale;
                        var lineWeight = oldRef.LineWeight;
                        bool visible = oldRef.Visible;

                        var attrValues = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        if (preserveAttributes)
                        {
                            foreach (ObjectId attId in oldRef.AttributeCollection)
                            {
                                var att = tr.GetObject(attId, OpenMode.ForRead) as AttributeReference;
                                if (att != null)
                                    attrValues[att.Tag] = att.TextString;
                            }
                        }

                        var ownerBtr = (BlockTableRecord)tr.GetObject(oldRef.OwnerId, OpenMode.ForWrite);

                        string newLayer;
                        if (changeLayer && !string.IsNullOrEmpty(targetLayerName))
                            newLayer = targetLayerName;
                        else if (keepSourceLayer)
                            newLayer = sourceLayer;
                        else
                            newLayer = oldLayer;

                        var newRef = new BlockReference(position, sourceDefId)
                        {
                            Rotation = rotation,
                            ScaleFactors = scale,
                            Layer = newLayer,
                            ColorIndex = (short)colorIdx,
                            Linetype = linetype,
                            LinetypeScale = ltScale,
                            LineWeight = lineWeight,
                            Visible = visible
                        };

                        ownerBtr.AppendEntity(newRef);
                        tr.AddNewlyCreatedDBObject(newRef, true);

                        if (preserveAttributes && attrValues.Count > 0)
                        {
                            var sourceBtr = (BlockTableRecord)tr.GetObject(sourceDefId, OpenMode.ForRead);
                            if (sourceBtr.HasAttributeDefinitions)
                            {
                                foreach (ObjectId defId in sourceBtr)
                                {
                                    var attDef = tr.GetObject(defId, OpenMode.ForRead) as AttributeDefinition;
                                    if (attDef == null || attDef.Constant) continue;
                                    if (!attrValues.ContainsKey(attDef.Tag)) continue;

                                    var newAtt = new AttributeReference();
                                    newAtt.SetAttributeFromBlock(attDef, newRef.BlockTransform);
                                    newAtt.TextString = attrValues[attDef.Tag];
                                    newAtt.Position = attDef.Position.TransformBy(newRef.BlockTransform);
                                    newRef.AttributeCollection.AppendAttribute(newAtt);
                                    tr.AddNewlyCreatedDBObject(newAtt, true);
                                }
                            }
                        }

                        oldRef.Erase();
                        success++;
                    }
                    catch (System.Exception ex)
                    {
                        failed++;
                        failedReasons.Add(ex.Message);
                    }
                }

                if (deleteSource && !sourceId.IsNull && !sourceId.IsErased)
                {
                    try
                    {
                        var sref = tr.GetObject(sourceId, OpenMode.ForWrite) as BlockReference;
                        if (sref != null && !sref.IsErased)
                        {
                            sref.Erase();
                            Utils.Print("  (đã xóa block nguồn – mẫu)");
                        }
                    }
                    catch { }
                }

                tr.Commit();
            }

            ed.Regen();
            Utils.Print($"✅ Đã thay {success} block đích → thành '{sourceBlockName}'.");
            if (failed > 0)
            {
                Utils.Print($"⚠ Không thể thay {failed} block:");
                foreach (var r in failedReasons.Take(5))
                    Utils.Print($"   • {r}");
            }
        }

        private static bool PickSourceBlock(Editor ed, Database db,
            out ObjectId sourceId, out string blockName, out string layer)
        {
            sourceId = ObjectId.Null;
            blockName = null;
            layer = null;

            var peo = new PromptEntityOptions("\nChọn BLOCK NGUỒN (mẫu – sẽ không bị thay): ");
            peo.SetRejectMessage("\nĐối tượng không phải block.");
            peo.AddAllowedClass(typeof(BlockReference), false);

            var per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK) return false;

            sourceId = per.ObjectId;

            using (var tr = db.TransactionManager.StartTransaction())
            {
                var br = (BlockReference)tr.GetObject(sourceId, OpenMode.ForRead);
                blockName = GetEffectiveBlockName(tr, br);
                layer = br.Layer;
                tr.Commit();
            }
            return true;
        }

        private static string GetEffectiveBlockName(Transaction tr, BlockReference br)
        {
            if (br.IsDynamicBlock)
            {
                var btr = (BlockTableRecord)tr.GetObject(br.DynamicBlockTableRecord, OpenMode.ForRead);
                return btr.Name;
            }
            return br.Name;
        }

        private static List<ObjectId> CollectAllInstancesByNames(Database db, HashSet<string> names, ObjectId sourceId)
        {
            var result = new List<ObjectId>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId btrId in bt)
                {
                    var btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
                    foreach (ObjectId refId in btr.GetBlockReferenceIds(true, true))
                    {
                        if (refId == sourceId) continue;
                        var br = tr.GetObject(refId, OpenMode.ForRead) as BlockReference;
                        if (br == null) continue;

                        string name = GetEffectiveBlockName(tr, br);
                        if (names.Contains(name))
                            result.Add(refId);
                    }
                }
                tr.Commit();
            }
            return result;
        }

        private static List<string> GetAllBlockNames(Database db)
        {
            var list = new List<string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId id in bt)
                {
                    var btr = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (btr.IsLayout) continue;
                    if (btr.Name.StartsWith("*")) continue;
                    if (btr.GetBlockReferenceIds(true, false).Count == 0) continue;
                    list.Add(btr.Name);
                }
                tr.Commit();
            }
            return list.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static List<string> GetAllLayers(Database db)
        {
            var list = new List<string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in lt)
                {
                    var lay = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (lay.Name != "Defpoints")
                        list.Add(lay.Name);
                }
                tr.Commit();
            }
            return list.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    // ═══════════════════════════════════════════════════════════
    //  FORM – giữ đủ chức năng cũ
    // ═══════════════════════════════════════════════════════════
    public class BlockReplaceForm : Form
    {
        private Label lblSourceName;
        private Label lblSourceLayer;
        private Button btnRepickSource;

        private CheckBox chkUsePickedList;
        private ListBox lstTargets;
        private Button btnRemoveTarget;
        private Button btnAddTargets;
        private readonly List<(ObjectId Id, string Name, string Layer)> _targets;

        private TextBox txtFilter;
        private ComboBox cboTarget;

        private CheckBox chkDeleteSource;
        private CheckBox chkPreserveAttr;
        private CheckBox chkAllSameName;
        private CheckBox chkKeepSourceLayer;
        private CheckBox chkChangeLayer;
        private Label lblLayerFilter;
        private TextBox txtLayerFilter;
        private ComboBox cboLayer;

        private Button btnOK;
        private Button btnCancel;

        private readonly List<string> _allBlocks;
        private readonly List<string> _allLayers;
        private readonly int _pickedCount;

        public string TargetBlock => cboTarget.Text?.Trim() ?? "";
        public bool DeleteSource => chkDeleteSource.Checked;
        public bool PreserveAttributes => chkPreserveAttr.Checked;
        public bool ApplyToAllSameName => chkAllSameName.Checked;
        public bool KeepSourceLayer => chkKeepSourceLayer.Checked;
        public bool ChangeLayer => chkChangeLayer.Checked;
        public string TargetLayer => cboLayer.Text?.Trim() ?? "";
        public bool UsePickedList => chkUsePickedList.Checked;

        /// <summary>Danh sách đích còn lại sau khi user xóa bớt trên form.</summary>
        public List<(ObjectId Id, string Name, string Layer)> RemainingTargetInfo =>
            new List<(ObjectId, string, string)>(_targets);

        public List<ObjectId> RemainingTargetIds =>
            _targets.Select(t => t.Id).ToList();

        public bool RepickSourceRequested { get; private set; } = false;
        public bool AddTargetsRequested { get; private set; } = false;

        public BlockReplaceForm(
            string sourceName,
            string sourceLayer,
            List<string> blocks,
            List<string> layers,
            string preTarget,
            List<(ObjectId Id, string Name, string Layer)> pickedInfo,
            bool preDeleteSource,
            bool prePreserveAttr,
            bool preAllSameName,
            bool preChangeLayer,
            string preLayer,
            bool preKeepSourceLayer,
            bool usePickedList)
        {
            _allBlocks = blocks ?? new List<string>();
            _allLayers = layers ?? new List<string>();
            _targets = pickedInfo != null
                ? new List<(ObjectId, string, string)>(pickedInfo)
                : new List<(ObjectId, string, string)>();
            _pickedCount = _targets.Count;

            this.Text = "BLREPLACE – Thay block đích thành block nguồn";
            this.ClientSize = new Size(520, 620);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;

            int y = 12;

            var lblSrcTitle = new Label
            {
                Text = "BLOCK NGUỒN (mẫu – không bị thay):",
                Left = 20,
                Top = y,
                Width = 300,
                Font = new WinFont(this.Font, FontStyle.Bold),
                ForeColor = Color.DarkBlue
            };
            y += 22;

            lblSourceName = new Label
            {
                Text = sourceName,
                Left = 20,
                Top = y,
                Width = 360,
                Font = new WinFont(this.Font.FontFamily, 11f, FontStyle.Bold),
                ForeColor = Color.DarkRed
            };

            btnRepickSource = new Button
            {
                Text = "Chọn lại nguồn",
                Left = 390,
                Top = y - 4,
                Width = 110,
                Height = 28,
                BackColor = Color.FromArgb(255, 230, 230)
            };
            btnRepickSource.Click += (s, e) =>
            {
                RepickSourceRequested = true;
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };
            y += 24;

            lblSourceLayer = new Label
            {
                Text = $"Layer gốc: {sourceLayer}",
                Left = 20,
                Top = y,
                Width = 360,
                ForeColor = Color.DimGray
            };
            y += 28;

            chkUsePickedList = new CheckBox
            {
                Text = _pickedCount > 0
                    ? $"Dùng {_pickedCount} block đã pick / quét (tắt = chọn 1 tên từ list bên dưới)"
                    : "Chưa pick block → dùng list bên dưới",
                Left = 20,
                Top = y,
                Width = 480,
                Height = 22,
                Checked = usePickedList && _pickedCount > 0,
                Enabled = _pickedCount > 0,
                Font = new WinFont(this.Font, FontStyle.Bold),
                ForeColor = Color.DarkOliveGreen
            };
            // CheckedChanged gắn sau khi mọi control đã tạo (cuối constructor)
            y += 26;

            lstTargets = new ListBox
            {
                Left = 20,
                Top = y,
                Width = 370,
                Height = 100,
                Font = new WinFont("Consolas", 9f),
                SelectionMode = System.Windows.Forms.SelectionMode.MultiExtended
            };
            ReloadTargetList();

            btnRemoveTarget = new Button
            {
                Text = "Xóa khỏi list",
                Left = 400,
                Top = y,
                Width = 100,
                Height = 28,
                BackColor = Color.FromArgb(255, 220, 220)
            };
            btnRemoveTarget.Click += (s, e) => RemoveSelectedTargets();

            btnAddTargets = new Button
            {
                Text = "Thêm đích",
                Left = 400,
                Top = y + 34,
                Width = 100,
                Height = 28,
                BackColor = Color.FromArgb(220, 240, 220)
            };
            btnAddTargets.Click += (s, e) =>
            {
                AddTargetsRequested = true;
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            // Phím Delete cũng xóa
            lstTargets.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete)
                {
                    RemoveSelectedTargets();
                    e.Handled = true;
                }
            };
            y += 108;

            var lblFilter = new Label { Text = "Lọc:", Left = 20, Top = y + 3, Width = 40 };
            txtFilter = new TextBox { Left = 60, Top = y, Width = 440 };
            txtFilter.TextChanged += (s, e) => ApplyFilter();
            y += 28;

            var lblTarget = new Label { Text = "Block đích (1 tên):", Left = 20, Top = y + 3, Width = 110 };
            cboTarget = new ComboBox
            {
                Left = 130,
                Top = y,
                Width = 370,
                DropDownStyle = ComboBoxStyle.DropDown
            };
            ReloadCombo(cboTarget, _allBlocks);
            if (!string.IsNullOrEmpty(preTarget))
            {
                int idx = cboTarget.Items.IndexOf(preTarget);
                if (idx >= 0) cboTarget.SelectedIndex = idx;
                else cboTarget.Text = preTarget;
            }
            else if (cboTarget.Items.Count > 0)
                cboTarget.SelectedIndex = 0;
            y += 32;

            chkDeleteSource = new CheckBox
            {
                Text = "Xóa block NGUỒN sau khi thay xong (chỉ xóa instance mẫu)",
                Left = 20,
                Top = y,
                Width = 480,
                Height = 22,
                Checked = preDeleteSource,
                Font = new WinFont(this.Font, FontStyle.Bold),
                ForeColor = Color.DarkRed
            };
            y += 26;

            chkPreserveAttr = new CheckBox
            {
                Text = "Giữ giá trị ATTRIBUTE từ block đích cũ (nếu tag khớp)",
                Left = 20,
                Top = y,
                Width = 480,
                Height = 22,
                Checked = prePreserveAttr,
                Font = new WinFont(this.Font, FontStyle.Bold),
                ForeColor = Color.DarkBlue
            };
            y += 26;

            chkAllSameName = new CheckBox
            {
                Text = "Áp dụng cho TẤT CẢ block cùng tên với đích đã chọn",
                Left = 20,
                Top = y,
                Width = 480,
                Height = 22,
                Checked = preAllSameName,
                Font = new WinFont(this.Font, FontStyle.Bold),
                ForeColor = Color.DarkGreen
            };
            y += 30;

            chkKeepSourceLayer = new CheckBox
            {
                Text = "Dùng layer của block NGUỒN cho tất cả block mới",
                Left = 20,
                Top = y,
                Width = 480,
                Height = 22,
                Checked = preKeepSourceLayer,
                Font = new WinFont(this.Font, FontStyle.Bold),
                ForeColor = Color.DarkOrange
            };
            y += 26;

            chkChangeLayer = new CheckBox
            {
                Text = "Đổi sang layer chỉ định:",
                Left = 20,
                Top = y,
                Width = 200,
                Height = 22,
                Checked = preChangeLayer,
                Font = new WinFont(this.Font, FontStyle.Bold),
                ForeColor = Color.Purple
            };
            lblLayerFilter = new Label { Text = "Lọc:", Left = 230, Top = y + 2, Width = 35 };
            txtLayerFilter = new TextBox { Left = 270, Top = y, Width = 230 };
            txtLayerFilter.TextChanged += (s, e) => ApplyLayerFilter();
            y += 28;

            cboLayer = new ComboBox
            {
                Left = 20,
                Top = y,
                Width = 480,
                DropDownStyle = ComboBoxStyle.DropDown
            };
            ReloadCombo(cboLayer, _allLayers);
            if (!string.IsNullOrEmpty(preLayer))
            {
                int idx = cboLayer.Items.IndexOf(preLayer);
                if (idx >= 0) cboLayer.SelectedIndex = idx;
                else cboLayer.Text = preLayer;
            }
            else if (cboLayer.Items.Count > 0)
                cboLayer.SelectedIndex = 0;
            y += 32;

            EventHandler onLayerMode = (s, e) =>
            {
                bool keepOn = chkKeepSourceLayer.Checked;
                bool changeOn = chkChangeLayer.Checked;
                cboLayer.Enabled = changeOn;
                txtLayerFilter.Enabled = changeOn;
                lblLayerFilter.Enabled = changeOn;
                chkKeepSourceLayer.Enabled = !changeOn;
                chkChangeLayer.Enabled = !keepOn;
            };
            chkKeepSourceLayer.CheckedChanged += onLayerMode;
            chkChangeLayer.CheckedChanged += onLayerMode;

            var lblHint = new Label
            {
                Text = "💡 Tick \"Dùng n block đã pick\" + \"Tất cả cùng tên\" = thay mọi instance cùng tên.\n" +
                       "   Không tick layer nào = giữ layer của từng block đích cũ.",
                Left = 20,
                Top = y,
                Width = 480,
                Height = 38,
                ForeColor = Color.DimGray,
                Font = new WinFont(this.Font, FontStyle.Italic)
            };
            y += 45;

            btnOK = new Button
            {
                Text = "OK – Thực hiện",
                Left = 280,
                Top = y,
                Width = 110,
                Height = 32,
                BackColor = Color.FromArgb(200, 255, 200)
            };
            btnCancel = new Button
            {
                Text = "Cancel",
                Left = 400,
                Top = y,
                Width = 100,
                Height = 32
            };

            btnOK.Click += (s, e) =>
            {
                bool usingPicked = chkUsePickedList.Checked && _targets.Count > 0;
                if (!usingPicked && string.IsNullOrEmpty(TargetBlock))
                {
                    MessageBox.Show("Vui lòng chọn 1 block đích từ list hoặc pick trong model.",
                        "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    this.DialogResult = DialogResult.None;
                    return;
                }
                if (!usingPicked && string.Equals(TargetBlock, sourceName, StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Block đích trùng tên với block nguồn.",
                        "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    this.DialogResult = DialogResult.None;
                    return;
                }
                if (chkChangeLayer.Checked && string.IsNullOrEmpty(TargetLayer))
                {
                    MessageBox.Show("Vui lòng chọn Layer đích.",
                        "Thiếu thông tin", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    this.DialogResult = DialogResult.None;
                    return;
                }
                this.DialogResult = DialogResult.OK;
            };
            btnCancel.Click += (s, e) => this.DialogResult = DialogResult.Cancel;

            this.Controls.AddRange(new Control[]
            {
                lblSrcTitle, lblSourceName, btnRepickSource, lblSourceLayer,
                chkUsePickedList, lstTargets, btnRemoveTarget, btnAddTargets,
                lblFilter, txtFilter, lblTarget, cboTarget,
                chkDeleteSource, chkPreserveAttr, chkAllSameName,
                chkKeepSourceLayer, chkChangeLayer, lblLayerFilter, txtLayerFilter, cboLayer,
                lblHint, btnOK, btnCancel
            });

            this.AcceptButton = btnOK;
            this.CancelButton = btnCancel;

            chkUsePickedList.CheckedChanged += (s, e) => UpdateTargetControls();
            onLayerMode(null, EventArgs.Empty);
            UpdateTargetControls();
        }

        private void UpdateTargetControls()
        {
            // Null-safe: có thể được gọi trước khi toàn bộ control khởi tạo xong
            if (chkUsePickedList == null || cboTarget == null || txtFilter == null || btnRemoveTarget == null)
                return;

            bool usePicked = chkUsePickedList.Checked && _targets.Count > 0;
            cboTarget.Enabled = !usePicked;
            txtFilter.Enabled = !usePicked;
            chkUsePickedList.Enabled = _targets.Count > 0;
            if (_targets.Count == 0)
                chkUsePickedList.Checked = false;
            chkUsePickedList.Text = _targets.Count > 0
                ? $"Dùng {_targets.Count} block đã pick / quét (tắt = chọn 1 tên từ list bên dưới)"
                : "Chưa còn block trong list → dùng list bên dưới";
            btnRemoveTarget.Enabled = _targets.Count > 0;
        }

        private void ReloadTargetList()
        {
            if (lstTargets == null) return;

            lstTargets.BeginUpdate();
            lstTargets.Items.Clear();
            for (int i = 0; i < _targets.Count; i++)
            {
                var t = _targets[i];
                lstTargets.Items.Add($"{i + 1,3}. {t.Name,-28} Layer: {t.Layer}");
            }
            lstTargets.EndUpdate();
            UpdateTargetControls();
        }

        private void RemoveSelectedTargets()
        {
            if (lstTargets.SelectedIndices.Count == 0)
            {
                MessageBox.Show("Chọn 1 hoặc nhiều dòng trong list rồi bấm Xóa (hoặc phím Delete).",
                    "Chưa chọn", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // Xóa từ cuối lên để không lệch index
            var indices = lstTargets.SelectedIndices.Cast<int>().OrderByDescending(i => i).ToList();
            foreach (int i in indices)
            {
                if (i >= 0 && i < _targets.Count)
                    _targets.RemoveAt(i);
            }
            ReloadTargetList();
        }

        private void ApplyFilter()
        {
            string filter = txtFilter.Text?.Trim() ?? "";
            string current = cboTarget.Text?.Trim();
            List<string> src = string.IsNullOrEmpty(filter)
                ? _allBlocks
                : _allBlocks.Where(x => x.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            ReloadCombo(cboTarget, src);
            if (!string.IsNullOrEmpty(current))
                cboTarget.Text = current;
            else if (cboTarget.Items.Count > 0)
                cboTarget.SelectedIndex = 0;
        }

        private void ApplyLayerFilter()
        {
            string filter = txtLayerFilter.Text?.Trim() ?? "";
            string current = cboLayer.Text?.Trim();
            List<string> src = string.IsNullOrEmpty(filter)
                ? _allLayers
                : _allLayers.Where(x => x.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            ReloadCombo(cboLayer, src);
            if (!string.IsNullOrEmpty(current))
                cboLayer.Text = current;
            else if (cboLayer.Items.Count > 0)
                cboLayer.SelectedIndex = 0;
        }

        private static void ReloadCombo(ComboBox cbo, List<string> items)
        {
            cbo.BeginUpdate();
            cbo.Items.Clear();
            cbo.Items.AddRange(items.ToArray());
            cbo.EndUpdate();
        }
    }
}
