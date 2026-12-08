using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace IFCInfo
{
    public static class FamilySourceMatcher
    {
        private static string Key(string value)=>Regex.Replace((value??"").Trim(),@"\s*:\s*",":");
        public static ReplacementTypeOption Resolve(AirTerminalRow row,IEnumerable<ReplacementTypeOption> choices,long category)
        {
            var available=choices.Where(t=>t.Id>0&&t.CategoryId==category&&t.Kind=="Family"&&t.Supported).ToList();
            // The related IFC type is authoritative. Never fall back to another family
            // with the same short type name when the qualified family/type was supplied.
            var names=!string.IsNullOrWhiteSpace(row.DuctSource?.TypeName)?new List<string>{row.DuctSource.TypeName}:
                (row.IfcProperties??new List<IfcPropertyValue>()).Where(p=>p.Scope=="Type"&&(p.Name=="Name"||p.Name=="Reference"||p.Name=="Type Name")).Select(p=>p.Value).Where(n=>!string.IsNullOrWhiteSpace(n)).ToList();
            if(names.Count==0)names.Add(!string.IsNullOrWhiteSpace(row.DuctSource?.Name)?row.DuctSource.Name:row.Name);
            var qualified=names.Where(n=>Key(n).Contains(":")).ToList();
            var exact=available.Where(t=>(qualified.Count>0?qualified:names).Any(n=>string.Equals(Key(t.Label),Key(n),StringComparison.OrdinalIgnoreCase))).ToList();
            if(exact.Count>0)return exact.Count==1?exact[0]:null;
            if(qualified.Count>0)return null;
            var shortMatches=available.Where(t=>names.Any(n=>!string.IsNullOrWhiteSpace(n)&&string.Equals(Key(t.Label).Split(':').Last(),Key(n),StringComparison.OrdinalIgnoreCase))).ToList();
            return shortMatches.Count==1?shortMatches[0]:null;
        }
    }
}
