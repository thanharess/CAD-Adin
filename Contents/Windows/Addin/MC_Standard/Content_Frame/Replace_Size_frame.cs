using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;

[assembly: CommandClass(typeof(AcadmAutoTools.StdPartDiagnostic))]

namespace AcadmAutoTools
{
    public class StdPartDiagnostic
    {
        [CommandMethod("DUMP_STDPART", CommandFlags.Modal)]
        public void DumpStdPart()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            Editor ed = doc.Editor;
            PromptEntityOptions opt = new PromptEntityOptions(
                "\nChon doi tuong STDPART2D can kiem tra: ");
            opt.SetRejectMessage("\nHay chon doi tuong STDPART2D.");
            opt.AddAllowedClass(typeof(Entity), false);

            PromptEntityResult res = ed.GetEntity(opt);
            if (res.Status != PromptStatus.OK) return;

            StringBuilder sb = new StringBuilder(8192);
            ObjectId selectedId = res.ObjectId;
            string handle = "UNKNOWN";

            using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
            {
                Entity ent = tr.GetObject(selectedId, OpenMode.ForRead, false) as Entity;
                if (ent == null)
                {
                    ed.WriteMessage("\nKhong doc duoc Entity.");
                    return;
                }

                handle = ent.Handle.ToString();
                Add(sb, "========== STDPART DIAGNOSTIC ==========");
                Add(sb, "Handle: " + handle);
                Add(sb, "DXF name: " + Safe(delegate { return ent.GetRXClass().DxfName; }));
                Add(sb, "Runtime class: " + Safe(delegate { return ent.GetRXClass().Name; }));
                Add(sb, "ObjectId: " + ent.ObjectId);
                Add(sb, "OwnerId: " + ent.OwnerId);
                Add(sb, "Layer: " + Safe(delegate { return ent.Layer; }));
                Add(sb, "Linetype: " + Safe(delegate { return ent.Linetype; }));
                Add(sb, "Color index: " + Safe(delegate {
                    return ent.ColorIndex.ToString(CultureInfo.InvariantCulture);
                }));

                try
                {
                    Extents3d ex = ent.GeometricExtents;
                    Add(sb, string.Format(CultureInfo.InvariantCulture,
                        "Extents Min: X={0:R}, Y={1:R}, Z={2:R}",
                        ex.MinPoint.X, ex.MinPoint.Y, ex.MinPoint.Z));
                    Add(sb, string.Format(CultureInfo.InvariantCulture,
                        "Extents Max: X={0:R}, Y={1:R}, Z={2:R}",
                        ex.MaxPoint.X, ex.MaxPoint.Y, ex.MaxPoint.Z));
                    Add(sb, string.Format(CultureInfo.InvariantCulture,
                        "Extents Size: X={0:R}, Y={1:R}, Z={2:R}",
                        ex.MaxPoint.X - ex.MinPoint.X,
                        ex.MaxPoint.Y - ex.MinPoint.Y,
                        ex.MaxPoint.Z - ex.MinPoint.Z));
                }
                catch (System.Exception ex)
                {
                    Add(sb, "GeometricExtents ERROR: " + ex.Message);
                }

                DumpXData(ent, doc.Database, tr, sb);
                DumpExtensionDictionary(ent, tr, sb);
                DumpComObject(ent, sb);
                tr.Commit();
            }

            Add(sb, "========== END ==========");
            string outPath = Path.Combine(
                Path.GetTempPath(),
                "STDPART_" + handle + "_diagnostic.txt");

            try
            {
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(true));
                ed.WriteMessage("\nDa kiem tra xong. File ket qua: " + outPath);
                ed.WriteMessage("\nDXF class: " + GetDxfName(doc.Database, selectedId));
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("\nKhong ghi duoc file log: " + ex.Message);
                ed.WriteMessage("\n" + sb.ToString());
            }
        }

        private static string GetDxfName(Database db, ObjectId id)
        {
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    Entity e = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    return e == null ? "<null>" : e.GetRXClass().DxfName;
                }
            }
            catch
            {
                return "<unavailable>";
            }
        }

        private static void DumpXData(Entity ent, Database db, Transaction tr, StringBuilder sb)
        {
            Add(sb, "--- XDATA ---");
            try
            {
                RegAppTable rat = (RegAppTable)tr.GetObject(
                    db.RegAppTableId, OpenMode.ForRead);

                int found = 0;
                foreach (ObjectId id in rat)
                {
                    RegAppTableRecord rec =
                        tr.GetObject(id, OpenMode.ForRead) as RegAppTableRecord;
                    if (rec == null) continue;

                    try
                    {
                        ResultBuffer rb = ent.GetXDataForApplication(rec.Name);
                        if (rb == null) continue;

                        using (rb)
                        {
                            found++;
                            Add(sb, "APP: " + rec.Name);
                            foreach (TypedValue tv in rb)
                            {
                                Add(sb, "  Code=" + tv.TypeCode +
                                    " Value=" + FormatValue(tv.Value));
                            }
                        }
                    }
                    catch (System.Exception ex)
                    {
                        Add(sb, "APP " + rec.Name + " ERROR: " + ex.Message);
                    }
                }

                if (found == 0)
                    Add(sb, "No registered-application XData found.");
            }
            catch (System.Exception ex)
            {
                Add(sb, "XDATA ERROR: " + ex.Message);
            }
        }

        private static void DumpExtensionDictionary(
            Entity ent, Transaction tr, StringBuilder sb)
        {
            Add(sb, "--- EXTENSION DICTIONARY ---");
            try
            {
                if (ent.ExtensionDictionary.IsNull)
                {
                    Add(sb, "No ExtensionDictionary.");
                    return;
                }

                HashSet<ObjectId> visited = new HashSet<ObjectId>();
                DumpDictionary(ent.ExtensionDictionary, tr, sb, visited, 0);
            }
            catch (System.Exception ex)
            {
                Add(sb, "ExtensionDictionary ERROR: " + ex.Message);
            }
        }

        private static void DumpDictionary(
            ObjectId dictId,
            Transaction tr,
            StringBuilder sb,
            HashSet<ObjectId> visited,
            int depth)
        {
            if (dictId.IsNull || depth > 8 || visited.Contains(dictId))
                return;

            visited.Add(dictId);

            DBDictionary dict =
                tr.GetObject(dictId, OpenMode.ForRead, false) as DBDictionary;
            if (dict == null) return;

            string indent = new string(' ', depth * 2);

            foreach (DBDictionaryEntry entry in dict)
            {
                DBObject obj =
                    tr.GetObject(entry.Value, OpenMode.ForRead, false);

                Add(sb, indent + "Key: " + entry.Key +
                    " | Class: " +
                    (obj == null ? "<null>" : obj.GetRXClass().DxfName) +
                    " | Id: " + entry.Value);

                Xrecord xr = obj as Xrecord;
                if (xr != null)
                {
                    ResultBuffer data = xr.Data;
                    if (data != null)
                    {
                        using (data)
                        {
                            foreach (TypedValue tv in data)
                            {
                                Add(sb, indent + "  Code=" + tv.TypeCode +
                                    " Value=" + FormatValue(tv.Value));
                            }
                        }
                    }
                }

                if (obj is DBDictionary)
                    DumpDictionary(entry.Value, tr, sb, visited, depth + 1);
            }
        }

        private static void DumpComObject(Entity ent, StringBuilder sb)
        {
            Add(sb, "--- COM OBJECT ---");
            object comObject = null;

            try
            {
                comObject = ent.AcadObject;
                if (comObject == null)
                {
                    Add(sb, "AcadObject returned null.");
                    return;
                }

                Type t = comObject.GetType();
                Add(sb, "Is COM object: " + Marshal.IsComObject(comObject));
                Add(sb, "Managed type: " + t.FullName);

                // Marshal.GetTypeInfoName requires UCOMITypeInfo, not System.Type.
                // Avoid that invalid overload; the runtime type name is still useful.
                Add(sb, "Runtime type name: " + t.Name);

                string[] names = {
                    "ObjectName", "Handle", "Layer", "Name", "PartNumber",
                    "StockNumber", "Description", "Standard", "Size", "Length",
                    "Designation", "Data", "PartData", "Properties",
                    "ComponentProperties"
                };

                foreach (string name in names)
                {
                    object value = null;
                    try
                    {
                        value = t.InvokeMember(
                            name,
                            BindingFlags.GetProperty |
                            BindingFlags.Public |
                            BindingFlags.Instance |
                            BindingFlags.IgnoreCase,
                            null,
                            comObject,
                            null,
                            CultureInfo.InvariantCulture);

                        Add(sb, name + " = " + FormatValue(value));
                    }
                    catch (MissingMethodException)
                    {
                        // Property is not exposed by this COM object.
                    }
                    catch (TargetInvocationException ex)
                    {
                        Add(sb, name + " ERROR = " +
                            (ex.InnerException == null
                                ? ex.Message
                                : ex.InnerException.Message));
                    }
                    catch (System.Exception ex)
                    {
                        Add(sb, name + " ERROR = " + ex.Message);
                    }
                    finally
                    {
                        if (value != null && Marshal.IsComObject(value))
                        {
                            try { Marshal.ReleaseComObject(value); }
                            catch { }
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                Add(sb, "COM access ERROR: " + ex.Message);
            }
            finally
            {
                if (comObject != null && Marshal.IsComObject(comObject))
                {
                    try { Marshal.ReleaseComObject(comObject); }
                    catch { }
                }
            }
        }

        private static string FormatValue(object value)
        {
            if (value == null) return "<null>";

            byte[] bytes = value as byte[];
            if (bytes != null)
                return "byte[" + bytes.Length + "]";

            Array array = value as Array;
            if (array != null)
            {
                List<string> parts = new List<string>();
                foreach (object item in array)
                    parts.Add(Convert.ToString(item, CultureInfo.InvariantCulture));

                return "[" + string.Join(", ", parts.ToArray()) + "]";
            }

            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static string Safe(Func<string> action)
        {
            try
            {
                return action();
            }
            catch (System.Exception ex)
            {
                return "<error: " + ex.Message + ">";
            }
        }

        private static void Add(StringBuilder sb, string line)
        {
            sb.AppendLine(line);
        }
    }
}
