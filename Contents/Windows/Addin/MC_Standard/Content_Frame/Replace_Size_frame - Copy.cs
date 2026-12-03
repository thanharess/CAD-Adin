
using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;

namespace AcadmAutoTools
{
    public class MatchStdPartSizeOnly
    {
        [CommandMethod("DONG_BO_SIZE_STDPART", CommandFlags.Modal)]
        public void MatchStandardPartSizeOnly()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            Editor ed = doc.Editor;
            Database db = doc.Database;

            // 1. Chon thanh mau
            PromptEntityOptions peo = new PromptEntityOptions(
                "\nChon thanh STDPART2D mau: ");

            PromptEntityResult per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK) return;

            // 2. Kiem tra thanh mau
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Entity source = tr.GetObject(
                    per.ObjectId, OpenMode.ForRead) as Entity;

                if (source == null ||
                    !source.GetRXClass().DxfName.Equals(
                        "STDPART2D",
                        StringComparison.OrdinalIgnoreCase))
                {
                    ed.WriteMessage("\nThanh mau khong phai STDPART2D.");
                    return;
                }

                try
                {
                    Extents3d ext = source.GeometricExtents;

                    ed.WriteMessage("\nDa nhan dien thanh mau STDPART2D.");
                    ed.WriteMessage("\nHandle: " + source.Handle);
                    ed.WriteMessage("\nLayer: " + source.Layer);
                    ed.WriteMessage("\nTam mau: " + GetCenter(ext));
                }
                catch (System.Exception ex)
                {
                    ed.WriteMessage("\nKhong doc duoc hinh hoc mau: " + ex.Message);
                    return;
                }

                tr.Commit();
            }

            // 3. Chon cac thanh can thay the
            TypedValue[] filterList =
            {
                new TypedValue((int)DxfCode.Start, "STDPART2D")
            };

            SelectionFilter filter = new SelectionFilter(filterList);

            PromptSelectionOptions pso = new PromptSelectionOptions();
            pso.MessageForAdding =
                "\nChon cac thanh STDPART2D can thay bang mau: ";

            PromptSelectionResult psr = ed.GetSelection(pso, filter);

            if (psr.Status != PromptStatus.OK) return;

            ObjectId[] targetIds = psr.Value.GetObjectIds();

            int success = 0;
            int failed = 0;

            // 4. Copy va thay the
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                Entity source = tr.GetObject(
                    per.ObjectId, OpenMode.ForRead) as Entity;

                if (source == null) return;

                Extents3d sourceExt;

                try
                {
                    sourceExt = source.GeometricExtents;
                }
                catch
                {
                    ed.WriteMessage("\nKhong lay duoc vi tri thanh mau.");
                    return;
                }

                Point3d sourceCenter = GetCenter(sourceExt);

                foreach (ObjectId id in targetIds)
                {
                    if (id == per.ObjectId) continue;

                    try
                    {
                        Entity target = tr.GetObject(
                            id, OpenMode.ForRead) as Entity;

                        if (target == null) continue;

                        Extents3d targetExt = target.GeometricExtents;
                        Point3d targetCenter = GetCenter(targetExt);

                        // Tinh vector dich chuyen
                        Vector3d moveVector =
                            targetCenter - sourceCenter;

                        // Clone nguyen doi tuong Standard 2D
                        Entity newPart = source.Clone() as Entity;

                        if (newPart == null)
                        {
                            failed++;
                            continue;
                        }

                        // Dua ban sao den dung tam vi tri cu
                        newPart.TransformBy(
                            Matrix3d.Displacement(moveVector));

                        // Them vao dung BlockTableRecord cua doi tuong cu
                        BlockTableRecord owner = tr.GetObject(
                            target.OwnerId,
                            OpenMode.ForWrite) as BlockTableRecord;

                        if (owner == null)
                        {
                            newPart.Dispose();
                            failed++;
                            continue;
                        }

                        owner.AppendEntity(newPart);
                        tr.AddNewlyCreatedDBObject(newPart, true);

                        // Xoa doi tuong cu
                        target.UpgradeOpen();
                        target.Erase();

                        success++;

                        ed.WriteMessage(
                            "\nThay thanh Handle " + target.Handle +
                            " thanh cong.");
                    }
                    catch (System.Exception ex)
                    {
                        failed++;
                        ed.WriteMessage(
                            "\nLoi thay thanh " + id + ": " + ex.Message);
                    }
                }

                tr.Commit();
            }

            ed.WriteMessage("\n========== KET QUA ==========");
            ed.WriteMessage("\nThanh thay thanh cong: " + success);
            ed.WriteMessage("\nThanh that bai: " + failed);
            ed.WriteMessage("\n============================");
        }

        private Point3d GetCenter(Extents3d ext)
        {
            return new Point3d(
                (ext.MinPoint.X + ext.MaxPoint.X) / 2.0,
                (ext.MinPoint.Y + ext.MaxPoint.Y) / 2.0,
                (ext.MinPoint.Z + ext.MaxPoint.Z) / 2.0);
        }
    }
}
