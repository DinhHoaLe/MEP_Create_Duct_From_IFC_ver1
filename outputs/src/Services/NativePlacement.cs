using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.DB.ExtensibleStorage;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
namespace IFCInfo
{
    internal static class NativePlacement
    {
        // Reuse the previous family source schema to preserve duplicate protection.
        internal static readonly Guid Tracking=new Guid("40333d70-0718-419c-8588-c342475082c6");
        internal static void Execute(UIDocument ui,RevitLinkInstance link,IFCInfoWindow window)
        {
            var request=window.Replacement; if (request==null) return;
            if (!SupportedCategories.Contains(request.SourceCategoryId))
                throw new InvalidOperationException("This category is not supported.");
            var doc=ui.Document; var linked=link.GetLinkDocument();
            if (linked==null || doc.IsReadOnly || doc.IsFamilyDocument) throw new InvalidOperationException("An editable project and a loaded link are required.");
            var type=doc.GetElement(ElementIds.Create(request.TypeId)) as ElementType;
            var level=doc.GetElement(ElementIds.Create(request.LevelId)) as Level;
            if (type==null || level==null) throw new InvalidOperationException("The type/level no longer exists.");
            if (type is PipeType && !(doc.GetElement(ElementIds.Create(request.SystemTypeId)) is PipingSystemType))
                throw new InvalidOperationException("Select a valid piping system type to create pipes.");
            if (request.SourceCategoryId == 0 || type.Category?.Id.Number() != request.SourceCategoryId)
                throw new InvalidOperationException("The target type category must match the IFC source category.");
            foreach (string sourceId in request.SourceIds)
            {
                var sourceElement=linked.GetElement(ElementIds.Create(long.Parse(sourceId)));
                if (sourceElement?.Category?.Id.Number() != request.SourceCategoryId)
                    throw new InvalidOperationException("Source " + sourceId + " no longer exists or belongs to a different category. Reload the IFC source list.");
            }
            var symbol=type as FamilySymbol;
            if(symbol!=null)foreach(var id in request.SourceIds) {
                var mapped=request.SourceTypeIds.TryGetValue(id,out long mappedTypeId)?doc.GetElement(ElementIds.Create(mappedTypeId)) as FamilySymbol:symbol;
                if(mapped==null||mapped.Category?.Id!=symbol.Category?.Id||mapped.Family.FamilyPlacementType!=symbol.Family.FamilyPlacementType)throw new InvalidOperationException("Mapped families require the same category and placement method. Split the selection into separate runs.");
                if(request.SourceLevelIds.TryGetValue(id,out long mappedLevelId)&&!(doc.GetElement(ElementIds.Create(mappedLevelId)) is Level))throw new InvalidOperationException("A mapped reference level no longer exists.");
            }
            Reference hostReference=null; PlanarFace hostFace=null; Element host=null;
            if (symbol!=null && (symbol.Family.FamilyPlacementType==FamilyPlacementType.OneLevelBasedHosted || symbol.Family.FamilyPlacementType==FamilyPlacementType.WorkPlaneBased))
            {
                hostReference=ui.Selection.PickObject(ObjectType.Face,new HostFilter(doc),"Select a planar host face in the host model for this run");
                host=doc.GetElement(hostReference.ElementId); hostFace=host.GetGeometryObjectFromReference(hostReference) as PlanarFace;
                if (hostFace==null) throw new InvalidOperationException("The host must be a planar face.");
            }
            var schema=Schema.Lookup(Tracking); var existing=new HashSet<string>(DuctCreation.ExistingKeys(doc));
            if (schema!=null)
                foreach (var e in new FilteredElementCollector(doc).WhereElementIsNotElementType())
                {
                    var data=e.GetEntity(schema); if (data.IsValid()) existing.Add(data.Get<string>(schema.GetField("SourceKey")));
                }
            var reports=new List<DuctRunRow>(); var created=new List<ElementId>();
            var selectedRows=window.AirTerminals.Where(r=>request.SourceIds.Contains(r.ElementId)).ToList();
            foreach(var map in request.ParameterMappings)
                if(DuctParameterMapping.IsTypeTarget(doc,map.Target) || map.CreateMissing && map.ParameterBinding=="Type")
                    if(selectedRows.Where(map.Applies).GroupBy(r=>request.SourceTypeIds.TryGetValue(r.ElementId,out var targetType)?targetType:request.TypeId).Any(g=>g.Select(r=>IfcParameterMapping.Read(r,map.Source)).Where(v=>v!=null).Distinct().Count()>1))
                        throw new InvalidOperationException("Different IFC values for shared Type parameter '"+map.Target+"'. Use Instance binding or separate target types.");
            string run=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" | "+Guid.NewGuid(); bool rolledBack=false;
            using (var group=new TransactionGroup(doc,"IFC - Place native elements"))
            {
                group.Start();
                try
                {
                    if(request.ParameterMappings.Count>0)DuctCreation.RunTransaction(doc,"IFC - Prepare mapped parameters",()=>DuctParameterMapping.Ensure(doc,request.ParameterMappings,(BuiltInCategory)request.SourceCategoryId));
                    foreach (string id in request.SourceIds.Distinct())
                    {
                        var row=window.AirTerminals.First(r=>r.ElementId==id);
                        var report=new DuctRunRow { RunId=run,SourceId=id,IfcGuid=row.IfcGuid,IfcPsets=IfcPropertyStorage.Text(row) }; reports.Add(report);
                        try
                        {
                            if(request.SourceSystemTypeIds.TryGetValue(id,out long sourceSystem))request.SystemTypeId=sourceSystem;
                            else if(request.SystemTypes.TryGetValue(row.SystemType??"",out long mappedSystem)) request.SystemTypeId=mappedSystem;
                            var placementType=request.SourceTypeIds.TryGetValue(id,out long sourceType)?doc.GetElement(ElementIds.Create(sourceType)) as ElementType:type;
                            if(placementType==null || placementType.Category?.Id.Number()!=request.SourceCategoryId)throw new InvalidOperationException("The mapped target type no longer exists or has a different category.");
                            if(placementType is PipeType && !(doc.GetElement(ElementIds.Create(request.SystemTypeId)) is PipingSystemType))throw new InvalidOperationException("The mapped piping system type is invalid.");
                            var source=linked.GetElement(ElementIds.Create(long.Parse(id)));
                            var placementSymbol=placementType as FamilySymbol;
                            var placementLevel=request.SourceLevelIds.TryGetValue(id,out long levelId)?doc.GetElement(ElementIds.Create(levelId)) as Level:level;
                            if(placementLevel==null)throw new InvalidOperationException("The mapped target level no longer exists.");
                            if (source==null) throw new InvalidOperationException("Source not found.");
                            string key=link.UniqueId+"|"+(string.IsNullOrWhiteSpace(row.IfcGuid)?source.UniqueId:row.IfcGuid);
                            if (existing.Contains(key)) { report.Status="Skipped"; report.Reason="This source has already been created by the tool."; continue; }
                            var adaptivePoints=new List<XYZ>();
                            if (placementSymbol!=null && placementSymbol.Family.FamilyPlacementType==FamilyPlacementType.Adaptive)
                            {
                                int count=AdaptiveComponentFamilyUtils.GetNumberOfPlacementPoints(placementSymbol.Family);
                                if (count<1) throw new InvalidOperationException("The adaptive family has no placement points.");
                                for (int i=0;i<count;i++) adaptivePoints.Add(ui.Selection.PickPoint("Source "+id+": pick adaptive point "+(i+1)+"/"+count));
                            }
                            else if (placementSymbol!=null && (placementSymbol.Family.FamilyPlacementType==FamilyPlacementType.CurveBased || placementSymbol.Family.FamilyPlacementType==FamilyPlacementType.CurveDrivenStructural) && !(source.Location is LocationCurve))
                            {
                                try { Path(source,link.GetTotalTransform(),row); }
                                catch (Exception)
                                {
                                    TaskDialog.Show("Family placement path","Source "+id+" has no readable centerline. Pick two points to place the line-based family; Esc cancels the run.");
                                    adaptivePoints.Add(ui.Selection.PickPoint("Source "+id+": family start point"));
                                    adaptivePoints.Add(ui.Selection.PickPoint("Source "+id+": family end point"));
                                }
                            }
                            Element placed=null;
                            DuctCreation.RunTransaction(doc,"IFC - Place "+id,()=>
                            {
                                if(placementSymbol!=null && SupportedCategories.IsFitting(request.SourceCategoryId))
                                    placed=FittingPlacement.Create(row,placementSymbol,()=>CreateFamily(doc,source,link.GetTotalTransform(),row,placementSymbol,placementLevel,request,hostReference,hostFace,host,adaptivePoints));
                                else if (placementSymbol!=null)
                                    placed=CreateFamily(doc,source,link.GetTotalTransform(),row,placementSymbol,placementLevel,request,hostReference,hostFace,host,adaptivePoints);
                                else if (request.Kind=="Wall" || request.Kind=="Floor" || request.Kind=="Roof")
                                    placed=NativeBuildingPlacement.Create(doc,source,link.GetTotalTransform(),placementType,placementLevel,request.Kind);
                                else placed=CreateCurve(doc,source,link.GetTotalTransform(),row,placementType,placementLevel,request);
                                if (placed==null) throw new InvalidOperationException("Revit did not return a new element.");
                                if (placed.Category?.Id!=type.Category?.Id) throw new InvalidOperationException("The resulting category does not match the selected type.");
                                DuctParameterMapping.Apply(placed,row,request.ParameterMappings);
                                SaveTracking(placed,key,row); IfcPropertyStorage.Save(placed,row);
                                if (placed is Duct duct)
                                {
                                    DuctCreation.RecordSource(duct,key,row,request.SystemTypeId);
                                    var snapshot=Path(source,link.GetTotalTransform(),row); snapshot.Source=row; snapshot.Key=key;
                                    DuctRevision.Save(duct,snapshot,run);
                                }
                            });
                            existing.Add(key); created.Add(placed.Id); report.TargetId=placed.Id.Number().ToString(); report.Success=true; report.Status="Placed";
                            report.Reason=request.Kind+" · "+placementType.Name+(symbol!=null ? " · Family uses the selected type dimensions; Psets retain source data." : " · Native geometry follows the source.");
                            if (adaptivePoints.Count>0) report.Reason+=" Control points were picked by the user in Revit.";
                        }
                        catch (Autodesk.Revit.Exceptions.OperationCanceledException) { report.Status="Cancelled"; throw; }
                        catch (Exception ex) { report.Status="Error"; report.Reason=ex.Message; if (!request.KeepSuccessful) throw; }
                    }
                    if (group.Assimilate()!=TransactionStatus.Committed) throw new InvalidOperationException("Could not complete the placement run.");
                }
                catch (Exception ex)
                {
                    if (group.GetStatus()==TransactionStatus.Started) group.RollBack(); rolledBack=true; created.Clear();
                    foreach (var row in reports.Where(r=>r.Success)) { row.Success=false; row.TargetId=""; row.Status="Rolled back"; row.Reason=ex.Message; }
                    reports.Add(new DuctRunRow { RunId=run,Status="Run rolled back",Reason=ex.Message });
                }
            }
            foreach (string id in request.SourceIds.Where(id=>!reports.Any(r=>r.SourceId==id)))
            {
                var row=window.AirTerminals.First(r=>r.ElementId==id);
                reports.Add(new DuctRunRow { RunId=run,SourceId=id,IfcGuid=row.IfcGuid,Status="Not processed",Reason="The run stopped.",IfcPsets=IfcPropertyStorage.Text(row) });
            }
            ui.Selection.SetElementIds(created);
            var result=new DuctCreationResultWindow(reports,rolledBack,()=>ui.Selection.SetElementIds(created),"Native element placement results");
            new System.Windows.Interop.WindowInteropHelper(result).Owner=ui.Application.MainWindowHandle; result.ShowDialog();
        }
        private static DuctPlanItem Path(Element source,Transform transform,AirTerminalRow row)
        {
            var item=DuctGeometryReader.Read(source,row.DuctSource);
            item.Start=transform.OfPoint(item.Start); item.End=transform.OfPoint(item.End); item.WidthAxis=transform.OfVector(item.WidthAxis).Normalize();
            return item;
        }
        private static Element CreateCurve(Document doc,Element source,Transform transform,AirTerminalRow row,ElementType type,Level level,ReplacementRequest request)
        {
            var path=Path(source,transform,row);
            if (request.LengthMm>0) path.End=path.Start+(path.End-path.Start).Normalize()*(request.LengthMm/304.8);
            if (path.Start.DistanceTo(path.End)<Math.Max(doc.Application.ShortCurveTolerance,1.0/120)) throw new InvalidOperationException("The run is too short.");
            var existing=new FilteredElementCollector(doc).OfClass(typeof(MEPCurve)).Cast<MEPCurve>()
                .Where(c=>c.Category?.Id==type.Category.Id).Select(c=>new { Curve=c,Line=(c.Location as LocationCurve)?.Curve as Line })
                .Where(c=>c.Line!=null).Select(c=>new DuctCoverage.Segment { Id=c.Curve.Id.Number(),
                    Start=new[] { c.Line.GetEndPoint(0).X,c.Line.GetEndPoint(0).Y,c.Line.GetEndPoint(0).Z },End=new[] { c.Line.GetEndPoint(1).X,c.Line.GetEndPoint(1).Y,c.Line.GetEndPoint(1).Z } });
            var overlap=DuctCoverage.Check(new[] { path.Start.X,path.Start.Y,path.Start.Z },new[] { path.End.X,path.End.Y,path.End.Z },existing,1.0/304.8);
            if (overlap.Ids.Count>0) throw new InvalidOperationException("Centerline overlaps elements in the same category: "+string.Join(",",overlap.Ids));
            MEPCurve curve;
            switch (request.Kind)
            {
                case "Duct":
                    var ductType=(DuctType)type;
                    if (ductType.Shape!=(path.Round?ConnectorProfileType.Round:ConnectorProfileType.Rectangular)) throw new InvalidOperationException("The duct type profile does not match the source.");
                    curve=Duct.Create(doc,ElementIds.Create(request.SystemTypeId),type.Id,level.Id,path.Start,path.End); break;
                case "Pipe":
                    if (!path.Round) throw new InvalidOperationException("Pipes require a circular profile.");
                    curve=Pipe.Create(doc,ElementIds.Create(request.SystemTypeId),type.Id,level.Id,path.Start,path.End); break;
                case "Conduit":
                    if (!path.Round) throw new InvalidOperationException("Conduits require a circular profile.");
                    curve=Conduit.Create(doc,type.Id,path.Start,path.End,level.Id); break;
                case "CableTray":
                    if (path.Round) throw new InvalidOperationException("Cable trays require a rectangular profile.");
                    curve=CableTray.Create(doc,type.Id,path.Start,path.End,level.Id); break;
                default: throw new InvalidOperationException("No native builder is available for this category.");
            }
            if (path.Round) SetDouble(curve,request.Kind=="Duct"?BuiltInParameter.RBS_CURVE_DIAMETER_PARAM:request.Kind=="Pipe"?BuiltInParameter.RBS_PIPE_DIAMETER_PARAM:BuiltInParameter.RBS_CONDUIT_DIAMETER_PARAM,path.Diameter);
            else
            {
                SetDouble(curve,request.Kind=="CableTray"?BuiltInParameter.RBS_CABLETRAY_WIDTH_PARAM:BuiltInParameter.RBS_CURVE_WIDTH_PARAM,path.Width);
                SetDouble(curve,request.Kind=="CableTray"?BuiltInParameter.RBS_CABLETRAY_HEIGHT_PARAM:BuiltInParameter.RBS_CURVE_HEIGHT_PARAM,path.Height);
                doc.Regenerate(); var c=curve.ConnectorManager.Connectors.Cast<Connector>().First(x=>x.ConnectorType==ConnectorType.End);
                var axis=(path.End-path.Start).Normalize(); var xAxis=c.CoordinateSystem.BasisX;
                double angle=Math.Atan2(axis.DotProduct(xAxis.CrossProduct(path.WidthAxis)),xAxis.DotProduct(path.WidthAxis));
                ElementTransformUtils.RotateElement(doc,curve.Id,Line.CreateUnbound(path.Start,axis),angle);
            }
            doc.Regenerate();
            var actual=(curve.Location as LocationCurve)?.Curve as Line;
            if (actual==null || !((actual.GetEndPoint(0).DistanceTo(path.Start)<0.002 && actual.GetEndPoint(1).DistanceTo(path.End)<0.002) ||
                (actual.GetEndPoint(1).DistanceTo(path.Start)<0.002 && actual.GetEndPoint(0).DistanceTo(path.End)<0.002))) throw new InvalidOperationException("The native centerline does not match.");
            var connector=curve.ConnectorManager.Connectors.Cast<Connector>().First(c=>c.ConnectorType==ConnectorType.End);
            if (path.Round ? connector.Shape!=ConnectorProfileType.Round || Math.Abs(connector.Radius*2-path.Diameter)>0.002 :
                connector.Shape!=ConnectorProfileType.Rectangular || Math.Abs(connector.Width-path.Width)>0.002 || Math.Abs(connector.Height-path.Height)>0.002 ||
                Math.Abs(connector.CoordinateSystem.BasisX.DotProduct(path.WidthAxis))<1-1e-6)
                throw new InvalidOperationException("Native dimensions/profile orientation do not match after creation.");
            if(curve.ReferenceLevel?.Id!=level.Id)throw new InvalidOperationException("The native reference level does not match the source mapping.");
            if (curve.GetTypeId()!=type.Id) throw new InvalidOperationException("The native type does not match the selection.");
            if (curve is Pipe && curve.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM)?.AsElementId()!=ElementIds.Create(request.SystemTypeId))
                throw new InvalidOperationException("The pipe system type does not match the selection.");
            if(curve is CableTray && request.ServiceTypes.TryGetValue(row.ElementId,out string service) && !string.IsNullOrWhiteSpace(service))
            {
                var parameter=curve.get_Parameter(BuiltInParameter.RBS_CTC_SERVICE_TYPE);
                if(parameter==null || parameter.IsReadOnly || parameter.StorageType!=StorageType.String || !parameter.Set(service) || parameter.AsString()!=service)
                    throw new InvalidOperationException("Could not assign the cable tray Service Type.");
            }
            return curve;
        }
        private static FamilyInstance CreateFamily(Document doc,Element source,Transform transform,AirTerminalRow row,FamilySymbol symbol,Level level,ReplacementRequest request,
            Reference hostRef,PlanarFace face,Element host,List<XYZ> adaptivePoints)
        {
            if (!symbol.IsActive) { symbol.Activate(); doc.Regenerate(); }
            var placement=symbol.Family.FamilyPlacementType;
            if(request.VerticalPositionMode=="Elevation from Level" && placement!=FamilyPlacementType.OneLevelBased && placement!=FamilyPlacementType.TwoLevelsBased)
                throw new InvalidOperationException("Elevation from Level is only supported by one-level and two-level families.");
            if(request.VerticalPositionMode=="Offset from Host" && placement!=FamilyPlacementType.OneLevelBasedHosted && placement!=FamilyPlacementType.WorkPlaneBased)
                throw new InvalidOperationException("Offset from Host is only supported by hosted and work-plane families.");
            if(request.VerticalPositionMode!="Follow IFC" && request.VerticalPositionMode!="Elevation from Level" && request.VerticalPositionMode!="Offset from Host")
                throw new InvalidOperationException("Unknown vertical positioning mode.");
            if (placement==FamilyPlacementType.Adaptive)
            {
                var adaptive=AdaptiveComponentInstanceUtils.CreateAdaptiveComponentInstance(doc,symbol);
                var points=AdaptiveComponentInstanceUtils.GetInstancePlacementPointElementRefIds(adaptive);
                if (points.Count!=adaptivePoints.Count) throw new InvalidOperationException("The number of adaptive points does not match.");
                for (int i=0;i<points.Count;i++) ((ReferencePoint)doc.GetElement(points[i])).Position=adaptivePoints[i];
                return adaptive;
            }
            var local=(source.Location as LocationPoint)?.Point;
            if (local==null)
            {
                var box=source.get_BoundingBox(null); if (box==null) throw new InvalidOperationException("The source has no insertion point or geometry.");
                local=box.Transform.OfPoint((box.Min+box.Max)*0.5);
            }
            var point=transform.OfPoint(local);
            if(request.VerticalPositionMode=="Elevation from Level")
                point=new XYZ(point.X,point.Y,level.ProjectElevation+UnitUtils.ConvertToInternalUnits(request.VerticalOffsetMm,UnitTypeId.Millimeters));
            double angle=request.RotationDegrees*Math.PI/180;
            FamilyInstance instance;
            var structure=symbol.Category.Id.Number()==(long)BuiltInCategory.OST_StructuralFraming ? StructuralType.Beam :
                symbol.Category.Id.Number()==(long)BuiltInCategory.OST_StructuralColumns ? StructuralType.Column : StructuralType.NonStructural;
            if (placement==FamilyPlacementType.CurveBased || placement==FamilyPlacementType.CurveDrivenStructural)
            {
                if (adaptivePoints.Count==2) return doc.Create.NewFamilyInstance(Line.CreateBound(adaptivePoints[0],adaptivePoints[1]),symbol,level,structure);
                var line=(source.Location as LocationCurve)?.Curve;
                if (line!=null) line=line.CreateTransformed(transform);
                else { var path=Path(source,transform,row); line=Line.CreateBound(path.Start,path.End); }
                return doc.Create.NewFamilyInstance(line,symbol,level,structure);
            }
            if (face!=null)
            {
                var projection=face.Project(point);
                if (projection==null || !face.IsInside(projection.UVPoint)) throw new InvalidOperationException("The source location is outside the selected host face.");
                point=projection.XYZPoint;
            }
            if (placement==FamilyPlacementType.WorkPlaneBased) instance=doc.Create.NewFamilyInstance(hostRef,point,face.XVector,symbol);
            else if (placement==FamilyPlacementType.OneLevelBasedHosted) instance=doc.Create.NewFamilyInstance(point,symbol,host,level,structure);
            else if (placement==FamilyPlacementType.OneLevelBased || placement==FamilyPlacementType.TwoLevelsBased)
                instance=doc.Create.NewFamilyInstance(point,symbol,level,structure);
            else throw new InvalidOperationException("Unsupported family placement: "+placement);
            doc.Regenerate();
            if (placement==FamilyPlacementType.TwoLevelsBased)
            {
                var top=doc.GetElement(ElementIds.Create(request.TopLevelId)) as Level;
                if (top==null || top.ProjectElevation<=point.Z) throw new InvalidOperationException("The top level must be above the placement point.");
                SetId(instance,BuiltInParameter.FAMILY_BASE_LEVEL_PARAM,level.Id); SetId(instance,BuiltInParameter.FAMILY_TOP_LEVEL_PARAM,top.Id);
                SetDouble(instance,BuiltInParameter.FAMILY_BASE_LEVEL_OFFSET_PARAM,point.Z-level.ProjectElevation);
                SetDouble(instance,BuiltInParameter.FAMILY_TOP_LEVEL_OFFSET_PARAM,0);
            }
            else if (placement==FamilyPlacementType.OneLevelBased && instance.Location is LocationPoint actual)
                ElementTransformUtils.MoveElement(doc,instance.Id,point-actual.Point);
            if(request.VerticalPositionMode=="Offset from Host")
                SetDouble(instance,BuiltInParameter.INSTANCE_FREE_HOST_OFFSET_PARAM,UnitUtils.ConvertToInternalUnits(request.VerticalOffsetMm,UnitTypeId.Millimeters));
            if (Math.Abs(angle)>1e-10) ElementTransformUtils.RotateElement(doc,instance.Id,Line.CreateUnbound(point,face?.FaceNormal??XYZ.BasisZ),angle);
            return instance;
        }
        private static void SetDouble(Element element,BuiltInParameter name,double value)
        {
            var p=element.get_Parameter(name); if (p==null || p.IsReadOnly || !p.Set(value) || Math.Abs(p.AsDouble()-value)>0.002) throw new InvalidOperationException("Could not set parameter "+name+" to match the source/type.");
        }
        private static void SetId(Element element,BuiltInParameter name,ElementId id)
        {
            var p=element.get_Parameter(name); if (p==null || p.IsReadOnly || !p.Set(id)) throw new InvalidOperationException("Could not set the family level.");
        }
        private static void SaveTracking(Element element,string key,AirTerminalRow row)
        {
            var schema=Schema.Lookup(Tracking);
            if (schema==null)
            {
                var builder=new SchemaBuilder(Tracking); builder.SetSchemaName("IFCInfoAirTerminalSource");
                foreach (var name in new[] { "SourceKey","IfcGuid","SourceSystemName","SourceSystemType" }) builder.AddSimpleField(name,typeof(string)); schema=builder.Finish();
            }
            var data=new Entity(schema); data.Set(schema.GetField("SourceKey"),key); data.Set(schema.GetField("IfcGuid"),row.IfcGuid??"");
            data.Set(schema.GetField("SourceSystemName"),row.SystemName??""); data.Set(schema.GetField("SourceSystemType"),row.SystemType??""); element.SetEntity(data);
        }
        private sealed class HostFilter : ISelectionFilter
        {
            private readonly Document doc; public HostFilter(Document doc) { this.doc=doc; }
            public bool AllowElement(Element e) => !(e is RevitLinkInstance);
            public bool AllowReference(Reference r,XYZ p) => doc.GetElement(r.ElementId)?.GetGeometryObjectFromReference(r) is PlanarFace;
        }
    }
}
