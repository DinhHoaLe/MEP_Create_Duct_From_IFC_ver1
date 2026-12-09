using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace IFCInfo
{
    public static class FittingClassification
    {
        public static readonly string[] Kinds={"Elbow","Tee","Wye","Cross","Transition","Tap","Union","Cap","Flange","Offset","MultiPort"};
        public static string PartType(string value)
        {
            string name=(value??"").Replace(" ","");
            foreach(string prefix in new[]{"LadderCableTray","ChannelCableTray","JunctionBox"})
                if(name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))name=name.Substring(prefix.Length);
            if(name.Equals("VerticalElbow",StringComparison.OrdinalIgnoreCase))return "Elbow";
            if(new[]{"TapAdjustable","TapPerpendicular","SpudAdjustable","SpudPerpendicular"}.Contains(name,StringComparer.OrdinalIgnoreCase))return "Tap";
            if(name.Equals("PipeFlange",StringComparison.OrdinalIgnoreCase))return "Flange";
            if(name.Equals("EndCap",StringComparison.OrdinalIgnoreCase))return "Cap";
            if(name.Equals("PipeMechanicalCoupling",StringComparison.OrdinalIgnoreCase))return "Union";
            return Kinds.FirstOrDefault(k=>k.Equals(name,StringComparison.OrdinalIgnoreCase))??"Unknown";
        }
        public static string FromNames(IEnumerable<string> names)
        {
            var found=new HashSet<string>();
            foreach(string name in names.Where(n=>!string.IsNullOrWhiteSpace(n)))
            {
                string text=name.ToLowerInvariant();
                // Whole words only. Branch is not enough to distinguish Tee, Wye and Tap.
                if(Regex.IsMatch(text,@"\b(elbow|bend|bogen)\b"))found.Add("Elbow");
                if(Regex.IsMatch(text,@"\b(tee|t-stück|t-stuck)\b"))found.Add("Tee");
                if(Regex.IsMatch(text,@"\b(wye|y-stück|y-stuck)\b"))found.Add("Wye");
                if(Regex.IsMatch(text,@"\b(cross|kreuzstück)\b"))found.Add("Cross");
                if(Regex.IsMatch(text,@"\b(transition|transformation|reducer|reduzierung|übergang)\b"))found.Add("Transition");
                if(Regex.IsMatch(text,@"\b(tap|shoe branch|sattelstutzen)\b"))found.Add("Tap");
                if(Regex.IsMatch(text,@"\b(union|coupling|muffe)\b"))found.Add("Union");
                if(Regex.IsMatch(text,@"\b(cap|blank end|end cap|endkappe)\b"))found.Add("Cap");
                if(Regex.IsMatch(text,@"\b(offset)\b"))found.Add("Offset");
                // 'Flanged elbow' describes the connection, not a standalone flange.
                if(Regex.IsMatch(text,@"\bflange\b")&&!Regex.IsMatch(text,@"\b(elbow|bend|tee|transition|reducer|cap|union|tap)\b"))found.Add("Flange");
            }
            return found.Count==1?found.Single():"Unknown";
        }
        public static bool Matches(AirTerminalRow row,ReplacementTypeOption target)=>row.FittingKind!="Unknown" && row.FittingKind==target.FittingKind;
    }
}
