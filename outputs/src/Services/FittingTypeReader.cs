using System;
using System.Linq;
using Autodesk.Revit.DB;

namespace IFCInfo
{
    internal static class FittingTypeReader
    {
        internal static string ReadTarget(FamilySymbol symbol)
        {
            if(symbol==null)return "Unknown";
            foreach(Element element in new Element[]{symbol,symbol.Family})
            foreach(var id in new[]{BuiltInParameter.FAMILY_CONTENT_PART_TYPE,BuiltInParameter.RBS_PART_TYPE})
            {
                var p=element.get_Parameter(id);
                if(p==null||p.StorageType!=StorageType.Integer)continue;
                var kind=FittingClassification.PartType(((PartType)p.AsInteger()).ToString());
                if(kind!="Unknown")return kind;
            }
            return "Unknown";
        }
        internal static void ReadSource(Element element,AirTerminalRow row)
        {
            string native=ReadTarget(element.Document.GetElement(element.GetTypeId()) as FamilySymbol);
            var explicitKinds=row.IfcProperties.Where(p=>new[]{"PartType","Part Type","FittingType","Fitting Type"}.Contains(p.Name,StringComparer.OrdinalIgnoreCase))
                .Select(p=>FittingClassification.PartType(p.Value)).Where(k=>k!="Unknown").Distinct().ToList();
            if(native!="Unknown")explicitKinds.Add(native);
            explicitKinds=explicitKinds.Distinct().ToList();
            row.FittingKind=explicitKinds.Count==1?explicitKinds[0]:explicitKinds.Count>1?"Unknown":
                FittingClassification.FromNames(new[]{row.Name,row.DuctSource?.Name,row.DuctSource?.TypeName});
            row.FittingKindDetail=explicitKinds.Count>1?"Conflicting Part Type metadata; classification is blocked.":
                explicitKinds.Count==1?"From native/IFC Part Type metadata.":row.FittingKind=="Unknown"?"No unique fitting kind in metadata or source names.":"From explicit fitting terms in IFC source/type names; verify the source classification.";
        }
    }
}
