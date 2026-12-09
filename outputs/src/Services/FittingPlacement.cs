using System;
using Autodesk.Revit.DB;

namespace IFCInfo
{
    // Separate entry points for future per-kind geometry/connection algorithms.
    // This iteration deliberately retains the existing basic instance placement.
    internal static class FittingPlacement
    {
        internal static FamilyInstance Create(AirTerminalRow row,FamilySymbol symbol,Func<FamilyInstance> basicPlacement)
        {
            string target=FittingTypeReader.ReadTarget(symbol);
            if(row.FittingKind=="Unknown"||target!=row.FittingKind)
                throw new InvalidOperationException("Fitting type mismatch or unknown: IFC="+row.FittingKind+", Revit="+target+". "+row.FittingKindDetail);
            switch(row.FittingKind)
            {
                case "Elbow":return CreateElbow(basicPlacement);
                case "Tee":return CreateTee(basicPlacement);
                case "Wye":return CreateWye(basicPlacement);
                case "Cross":return CreateCross(basicPlacement);
                case "Transition":return CreateTransition(basicPlacement);
                case "Tap":return CreateTap(basicPlacement);
                case "Union":return CreateUnion(basicPlacement);
                case "Cap":return CreateCap(basicPlacement);
                case "Flange":return CreateFlange(basicPlacement);
                case "Offset":return CreateOffset(basicPlacement);
                case "MultiPort":return CreateMultiPort(basicPlacement);
                default:throw new InvalidOperationException("Unsupported fitting type: "+row.FittingKind);
            }
        }
        private static FamilyInstance CreateElbow(Func<FamilyInstance> place)=>place();
        private static FamilyInstance CreateTee(Func<FamilyInstance> place)=>place();
        private static FamilyInstance CreateWye(Func<FamilyInstance> place)=>place();
        private static FamilyInstance CreateCross(Func<FamilyInstance> place)=>place();
        private static FamilyInstance CreateTransition(Func<FamilyInstance> place)=>place();
        private static FamilyInstance CreateTap(Func<FamilyInstance> place)=>place();
        private static FamilyInstance CreateUnion(Func<FamilyInstance> place)=>place();
        private static FamilyInstance CreateCap(Func<FamilyInstance> place)=>place();
        private static FamilyInstance CreateFlange(Func<FamilyInstance> place)=>place();
        private static FamilyInstance CreateOffset(Func<FamilyInstance> place)=>place();
        private static FamilyInstance CreateMultiPort(Func<FamilyInstance> place)=>place();
    }
}
