using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace IFCInfo
{
    public sealed class NativePlacementWindow : Window
    {
        private DockPanel embeddedBody;
        private FrameworkElement embeddedHeader;
        private Button embeddedBack;
        private TabControl confirmationTabs;
        public Action<ReplacementRequest> SubmitEmbedded {get;set;}
        public Action BackEmbedded {get;set;}
        public Action RequestReview {get;set;}
        public Action RequestSettings {get;set;}
        public Func<string> MappingSummary {get;set;}
        public Action RefreshConfirmation {get;private set;}
        public ReplacementRequest Request {get;private set;}
        public void SelectConfirmation(bool final){confirmationTabs.SelectedIndex=final?1:0;RefreshConfirmation();}
        private static string FamilyNameOf(ReplacementTypeOption type)
        {
            if(!string.IsNullOrWhiteSpace(type?.FamilyName))return type.FamilyName;
            string label=type?.Label??"";int split=label.IndexOf(" : ",StringComparison.Ordinal);
            return split<0?label:label.Substring(0,split);
        }
        private static string TypeNameOf(ReplacementTypeOption type)
        {
            if(!string.IsNullOrWhiteSpace(type?.TypeName))return type.TypeName;
            string label=type?.Label??"";int split=label.IndexOf(" : ",StringComparison.Ordinal);
            return split<0?label:label.Substring(split+3);
        }
        public FrameworkElement DetachBody()
        {
            ((Panel)embeddedBody.Parent).Children.Remove(embeddedBody);Content=null;
            embeddedHeader.Visibility=Visibility.Collapsed;embeddedBody.Margin=new Thickness(8);embeddedBack.IsCancel=false;
            if(RequestReview!=null){var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetBinding(ContentPresenter.ContentProperty,new Binding("SelectedContent"){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});confirmationTabs.Template=new ControlTemplate(typeof(TabControl)){VisualTree=presenter};}
            return embeddedBody;
        }
        private static FrameworkElement FieldHost(Control control)=>(FrameworkElement)((FrameworkElement)control.Parent).Parent;
        public NativePlacementWindow(List<AirTerminalRow> rows,List<ReplacementTypeOption> types,List<ReplacementLevelOption> levels,
            List<ReplacementTypeOption> systems=null,long sourceCategoryId=0,string sourceCategoryName=null,Func<string,long,List<ReplacementTypeOption>> loadFamily=null)
        {
            bool fitting=SupportedCategories.IsFitting(sourceCategoryId);
            Func<ReplacementTypeOption,bool> allowed=t=>!fitting || rows.Any(r=>FittingClassification.Matches(r,t));
            Title="Preview & Create — Family placement";Width=1100;Height=760;MinWidth=900;MinHeight=460;
            MaxHeight=SystemParameters.WorkArea.Height;WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
            FontFamily=new System.Windows.Media.FontFamily("Segoe UI");FontSize=14;Background=UiDesign.Background;
            var root=new DockPanel{Margin=new Thickness(28),Background=Background};embeddedBody=root;UiDesign.SetContent(this,root);
            var footer=new StackPanel{Margin=new Thickness(0,14,0,0)};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
            var status=IFCInfoWindow.Text("",13,"#9A5B12");footer.Children.Add(status);
            var buttons=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};footer.Children.Add(buttons);
            var back=IFCInfoWindow.Button("Back",false);back.Name="BackNativeSettings";back.IsCancel=true;embeddedBack=back;buttons.Children.Add(back);
            var review=IFCInfoWindow.Button("Review all settings →",true);review.Name="ReviewNativeSettings";buttons.Children.Add(review);
            var create=IFCInfoWindow.Button("Create "+rows.Count+" elements",true);create.Name="CreateNative";buttons.Children.Add(create);
            var header=new StackPanel{Margin=new Thickness(0,0,0,22)};embeddedHeader=header;
            header.Children.Add(IFCInfoWindow.Text("Preview & Create — Family placement",27,"#37322B"));
            header.Children.Add(IFCInfoWindow.Text("Review selected IFC elements and placement settings",14,"#716B63"));DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
            var options=new StackPanel{Name="NativeGeneralOptions"};var groups=new StackPanel{Name="NativeSourceGroups"};
            var columns=UiDesign.SettingsColumns(options,groups);columns.ColumnDefinitions[0].Width=new GridLength(340);
            columns.SizeChanged+=(s,e)=>columns.ColumnDefinitions[0].Width=new GridLength(columns.ActualWidth<850?260:340);
            confirmationTabs=new TabControl{Name="NativeConfirmationTabs"};UiDesign.StyleWorkflowTabs(confirmationTabs);
            var setupTab=new TabItem{Header="Settings",Content=columns};var finalBody=new DockPanel{Margin=new Thickness(8)};
            var finalTab=new TabItem{Header="Review & Create",Content=finalBody};confirmationTabs.Items.Add(setupTab);confirmationTabs.Items.Add(finalTab);root.Children.Add(confirmationTabs);
            string categoryName=sourceCategoryName??types.FirstOrDefault(t=>t.CategoryId==sourceCategoryId)?.CategoryName??"Source category unknown";
            var categoryBox=UiDesign.Field(options,"IFC category","Target family must belong to the source category","Source category",true,true);categoryBox.Name="TargetCategory";
            var category=new CategoryOption{Id=sourceCategoryId,Name=categoryName};categoryBox.ItemsSource=new[]{category};categoryBox.SelectedItem=category;categoryBox.IsEnabled=false;
            var mode=UiDesign.Field(options,"Setup mode","Manual selects targets; Auto can follow IFC for each source","Select mode",false,true);mode.Name="NativeSetupMode";mode.ItemsSource=new[]{"Manual","Auto"};mode.SelectedIndex=0;
            foreach(var target in types.Where(t=>t.Kind=="Family")){if(string.IsNullOrWhiteSpace(target.FamilyName))target.FamilyName=FamilyNameOf(target);if(string.IsNullOrWhiteSpace(target.TypeName))target.TypeName=TypeNameOf(target);}
            const string followFamily="Follow IFC — match family";
            var followType=new ReplacementTypeOption{Id=0,CategoryId=sourceCategoryId,Label="Follow IFC — match type",FamilyName="",TypeName="Follow IFC — match type"};
            var followLevel=new ReplacementLevelOption{Id=0,Label="Follow IFC — match name / elevation"};
            var sharedFamily=UiDesign.Field(options,"Family","Choose a target family, or follow each IFC source","Follow IFC",false,true);sharedFamily.Name="SharedNativeFamily";
            var sharedType=UiDesign.Field(options,"Type","Choose a type from the selected family","Follow IFC",false,true);sharedType.Name="SharedNativeType";sharedType.DisplayMemberPath="TypeName";
            sharedFamily.ItemsSource=new[]{followFamily}.Concat(types.Where(t=>t.CategoryId==sourceCategoryId&&t.Kind=="Family"&&t.Supported&&allowed(t)).Select(FamilyNameOf).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n,StringComparer.OrdinalIgnoreCase)).ToList();sharedFamily.SelectedItem=followFamily;
            sharedType.ItemsSource=new[]{followType};sharedType.SelectedItem=followType;
            var sharedLevel=UiDesign.Field(options,"Level","Apply one level to all sources, or follow IFC per source","Follow IFC",false,true);sharedLevel.Name="SharedNativeLevel";sharedLevel.ItemsSource=new[]{followLevel}.Concat(levels).ToList();sharedLevel.SelectedItem=followLevel;
            options.Children.Add(IFCInfoWindow.Text("Find family / type",14,"#37322B"));
            var search=new TextBox{Name="NativeTypeSearch",ToolTip="Filter loaded types in this IFC category"};UiDesign.StyleServiceEntry(search,true);options.Children.Add(search);
            var policy=UiDesign.Field(options,"On error","Keep successes or roll back the entire run","Run behavior",false,true);policy.Name="NativeErrorPolicy";
            policy.ItemsSource=new[]{"Roll back the entire run","Skip failures and keep successful results"};policy.SelectedIndex=0;
            var notes=IFCInfoWindow.Text("The IFC remains a reference. Point families use the source insertion point or geometry center. Hosted families need a host face; adaptive and line-based families can require points after final confirmation.\n\nPlacement uses the chosen family/type, level and rotation. It does not recreate the IFC shape exactly.",13,"#716B63");notes.Margin=new Thickness(0,16,0,0);options.Children.Add(notes);
            groups.Children.Add(new Border{Background=IFCInfoWindow.Brush("#E8E2DA"),CornerRadius=new CornerRadius(10),Padding=new Thickness(18,12,18,12),Margin=new Thickness(0,0,0,16),Child=IFCInfoWindow.Text("Selected: "+rows.Count+" elements · "+categoryName,16,"#6F6044")});
            var fields=new StackPanel{Margin=new Thickness(16)};
            var card=new Expander{Name="NativePlacementGroup",Header=categoryName+" · "+rows.Count+" elements",IsExpanded=true,Content=fields,Padding=new Thickness(10),Background=System.Windows.Media.Brushes.White,BorderBrush=IFCInfoWindow.Brush("#DDD6CE"),BorderThickness=new Thickness(1)};groups.Children.Add(card);
            if(fitting){card.Header=categoryName+" · "+string.Join(" / ",rows.Select(r=>r.FittingKind).Distinct())+" · "+rows.Count+" elements";card.ToolTip="Only matching Revit Part Types are listed. For mixed fitting kinds, use Follow IFC per source or filter one kind in Elements.";}
            var familyBox=UiDesign.Field(fields,"Family","Choose the family before choosing one of its types","Select family…",false);familyBox.Name="TargetFamily";familyBox.IsTextSearchEnabled=true;
            var typeBox=UiDesign.Field(fields,"Type","Types are filtered by the selected family","Select type…",false);typeBox.Name="TargetType";typeBox.DisplayMemberPath="TypeName";typeBox.IsTextSearchEnabled=true;
            var autoFamily=new ComboBox{Name="ResolvedNativeFamily",Style=familyBox.Style,MinHeight=familyBox.MinHeight,FontSize=familyBox.FontSize,Padding=familyBox.Padding,IsEnabled=false,Visibility=Visibility.Collapsed};((Panel)familyBox.Parent).Children.Add(autoFamily);
            var autoType=new ComboBox{Name="ResolvedNativeType",Style=typeBox.Style,MinHeight=typeBox.MinHeight,FontSize=typeBox.FontSize,Padding=typeBox.Padding,IsEnabled=false,Visibility=Visibility.Collapsed};((Panel)typeBox.Parent).Children.Add(autoType);
            var load=IFCInfoWindow.Button("Load Family (.rfa)…",false);load.Name="LoadPlacementFamily";load.Visibility=loadFamily==null?Visibility.Collapsed:Visibility.Visible;load.Margin=new Thickness(0,6,0,0);((Panel)familyBox.Parent).Children.Add(load);
            var placement=IFCInfoWindow.Text("",13,"#716B63");placement.Margin=new Thickness(0,6,0,0);((Panel)typeBox.Parent).Children.Add(placement);
            var levelBox=UiDesign.Field(fields,"Level","Reference level in the host model","Select level…",false,false,true);levelBox.Name="NativeReferenceLevel";levelBox.ItemsSource=new[]{followLevel}.Concat(levels).ToList();levelBox.SelectedItem=levels.FirstOrDefault()??followLevel;
            var autoLevel=new ComboBox{Name="ResolvedNativeLevel",Style=levelBox.Style,MinHeight=levelBox.MinHeight,FontSize=levelBox.FontSize,Padding=levelBox.Padding,IsEnabled=false,Visibility=Visibility.Collapsed};((Panel)levelBox.Parent).Children.Add(autoLevel);
            var verticalMode=UiDesign.Field(fields,"Vertical position","Follow IFC elevation or set an offset supported by the target family","Follow IFC",false,false);verticalMode.Name="NativeVerticalPosition";
            var verticalOffsetSlot=UiDesign.Field(fields,"Offset (mm)","Elevation from the selected level or offset from the host","",false);verticalOffsetSlot.Name="NativeVerticalOffsetSlot";verticalOffsetSlot.Visibility=Visibility.Collapsed;
            var verticalOffset=new TextBox{Name="NativeVerticalOffset",Text="0"};UiDesign.StyleServiceEntry(verticalOffset);((Panel)verticalOffsetSlot.Parent).Children.Add(verticalOffset);
            Func<AirTerminalRow,ReplacementTypeOption> resolveType=row=>
            {
                string selectedFamily=mode.SelectedIndex==1?sharedFamily.SelectedItem as string:familyBox.SelectedItem as string;
                var selectedType=(mode.SelectedIndex==1?sharedType:typeBox).SelectedItem as ReplacementTypeOption;
                if(string.IsNullOrWhiteSpace(selectedFamily))return null;
                if(selectedFamily==followFamily)return selectedType?.Id==0?FamilySourceMatcher.Resolve(row,types.Where(t=>!fitting||FittingClassification.Matches(row,t)),sourceCategoryId):null;
                var familyTypes=types.Where(t=>t.CategoryId==sourceCategoryId&&t.Kind=="Family"&&t.Supported&&(!fitting||FittingClassification.Matches(row,t))&&string.Equals(FamilyNameOf(t),selectedFamily,StringComparison.OrdinalIgnoreCase)).ToList();
                if(selectedType==null)return null;
                if(selectedType.Id>0)return familyTypes.FirstOrDefault(t=>t.Id==selectedType.Id);
                return FamilySourceMatcher.Resolve(row,familyTypes,sourceCategoryId);
            };
            Func<AirTerminalRow,ReplacementLevelOption> resolveLevel=row=>{var selected=(mode.SelectedIndex==1?sharedLevel:levelBox).SelectedItem as ReplacementLevelOption;return selected==null?null:selected.Id>0?selected:CurveLevelResolver.Resolve(row,levels);};
            Func<bool> compatible=()=>{var targets=rows.Select(resolveType).ToList();return targets.All(t=>t!=null&&t.Id>0&&t.CategoryId==sourceCategoryId&&t.Supported)&&targets.Select(t=>t.Kind+"|"+(t.Kind=="Family"?t.PlacementMode:"")).Distinct().Count()==1;};
            var topLevel=UiDesign.Field(fields,"Top level","Required for two-level families","Select top level…",false,false,true);topLevel.Name="NativeTopLevel";topLevel.ItemsSource=levels;if(levels.Count>1)topLevel.SelectedIndex=1;
            var systemBox=UiDesign.Field(fields,"System Type","Required for native duct or pipe runs","Select system…",true);systemBox.Name="TargetSystem";
            // Text fields reuse the same icon/title/hint layout as the line creation fields.
            var angleSlot=UiDesign.Field(fields,"Rotation","Additional rotation in degrees around Z or the selected host normal","",false);angleSlot.Visibility=Visibility.Collapsed;
            var angle=new TextBox{Name="NativeRotation",Text="0"};UiDesign.StyleServiceEntry(angle);((Panel)angleSlot.Parent).Children.Add(angle);
            var lengthSlot=UiDesign.Field(fields,"Run length","Millimetres; 0 preserves the source length","",false);lengthSlot.Visibility=Visibility.Collapsed;
            var length=new TextBox{Name="NativeRunLength",Text="0"};UiDesign.StyleServiceEntry(length);((Panel)lengthSlot.Parent).Children.Add(length);
            foreach(var grid in fields.Children.OfType<Grid>())grid.Margin=new Thickness(0,12,0,0);
            var table=new DataGrid{Name="NativeFinalReview",AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,CanUserDeleteRows=false};
            foreach(string property in new[]{"SourceId","Element","Category","Family","Type","Level","Vertical position","TopLevel","Rotation","Placement"})table.Columns.Add(new DataGridTextColumn{Header=property,Binding=new Binding(property),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});
            UiDesign.StyleTable(table);var finalNote=IFCInfoWindow.Text("",14,"#716B63");DockPanel.SetDock(finalNote,Dock.Top);finalBody.Children.Add(finalNote);finalBody.Children.Add(table);
            Func<string,double?> number=text=> {double value;if((double.TryParse(text,NumberStyles.Float,CultureInfo.CurrentCulture,out value)||double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out value))&&!double.IsNaN(value)&&!double.IsInfinity(value))return value;return null;};
            Func<bool> valid=()=> {
                var type=rows.Select(resolveType).FirstOrDefault();
                return compatible() && rows.All(row=>resolveLevel(row)!=null) && sourceCategoryId!=0 && rows.Count>0 && type!=null && type.CategoryId==sourceCategoryId && type.Supported && levelBox.SelectedItem!=null &&
                    ((type.Kind!="Duct"&&type.Kind!="Pipe")||systemBox.SelectedItem!=null) && (type.PlacementMode!="TwoLevelsBased"||topLevel.SelectedItem!=null) &&
                    (!angle.IsEnabled||number(angle.Text).HasValue&&Math.Abs(number(angle.Text).Value)<=360) && (!length.IsEnabled||number(length.Text).HasValue&&number(length.Text).Value>=0) && (FieldHost(verticalOffsetSlot).Visibility!=Visibility.Visible||number(verticalOffset.Text).HasValue);
            };
            bool updatingVerticalChoices=false;
            Action updateVerticalPosition=()=> {
                var target=rows.Select(resolveType).FirstOrDefault();
                var placement=target?.PlacementMode;
                var choices=new List<string>{"Follow IFC"};
                if(placement=="OneLevelBased"||placement=="TwoLevelsBased")choices.Add("Elevation from Level");
                if(placement=="OneLevelBasedHosted"||placement=="WorkPlaneBased")choices.Add("Offset from Host");
                string previous=verticalMode.SelectedItem as string;
                updatingVerticalChoices=true;
                try{verticalMode.ItemsSource=choices;verticalMode.SelectedItem=choices.Contains(previous)?previous:"Follow IFC";}
                finally{updatingVerticalChoices=false;}
                bool hasOffset=(string)verticalMode.SelectedItem!="Follow IFC";
                FieldHost(verticalOffsetSlot).Visibility=hasOffset?Visibility.Visible:Visibility.Collapsed;
                verticalOffset.IsEnabled=hasOffset;
            };
            RefreshConfirmation=()=> {
                bool final=confirmationTabs.SelectedItem==finalTab;review.Visibility=final?Visibility.Collapsed:Visibility.Visible;create.Visibility=final?Visibility.Visible:Visibility.Collapsed;create.IsEnabled=valid();
                var type=rows.Select(resolveType).FirstOrDefault();placement.Text=type?.Placement??"No unique IFC family/type match. Choose a loaded type manually or load the matching family.";
                var unresolved=rows.Where(row=>resolveType(row)==null||resolveLevel(row)==null).Select(row=>row.ElementId).ToList();
                bool auto=mode.SelectedIndex==1;sharedFamily.IsEnabled=sharedLevel.IsEnabled=auto;sharedType.IsEnabled=auto&&(sharedFamily.SelectedItem as string)!=followFamily;search.IsEnabled=true;
                familyBox.Visibility=typeBox.Visibility=levelBox.Visibility=auto?Visibility.Collapsed:Visibility.Visible;autoFamily.Visibility=autoLevel.Visibility=autoType.Visibility=auto?Visibility.Visible:Visibility.Collapsed;
                autoFamily.ItemsSource=new[]{((sharedFamily.SelectedItem as string)!=followFamily?"Project family — ":"Follow IFC — ")+string.Join("; ",rows.Select(row=>resolveType(row)==null?"Unresolved":FamilyNameOf(resolveType(row))).Distinct())};autoFamily.SelectedIndex=0;
                autoType.ItemsSource=new[]{((sharedType.SelectedItem as ReplacementTypeOption)?.Id>0?"Project type — ":"Follow IFC — ")+string.Join("; ",rows.Select(row=>resolveType(row)?.TypeName??TypeNameOf(resolveType(row))??"Unresolved").Distinct())};autoType.SelectedIndex=0;
                autoLevel.ItemsSource=new[]{((sharedLevel.SelectedItem as ReplacementLevelOption)?.Id>0?"Project level — ":"Follow IFC — ")+string.Join("; ",rows.Select(row=>resolveLevel(row)?.Label??"Unresolved").Distinct())};autoLevel.SelectedIndex=0;
                autoFamily.ToolTip=autoFamily.SelectedItem;autoType.ToolTip=autoType.SelectedItem;autoLevel.ToolTip=autoLevel.SelectedItem;
                bool selectedFamilyNeedsType=(auto?(sharedFamily.SelectedItem as string):(familyBox.SelectedItem as string))!=followFamily;
                status.Text=selectedFamilyNeedsType&&typeBox.Items.Count<=1?"No types found for this family. Select another family, clear the search or load a family (.rfa).":levels.Count==0?"The host model has no levels.":!valid()?"Select a compatible family and type, plus required levels. Check rotation (-360 to 360°) and length (≥ 0).":"";
                if(unresolved.Count>0)status.Text="Unresolved IFC family/type or level for source(s): "+string.Join(", ",unresolved.Take(8))+". Select a project target or load the matching family; no missing types/levels are created automatically.";
                else if(rows.Count>0&&!compatible())status.Text="Sources require different placement methods. Select a common family/type or split this selection into separate runs.";
                if(fitting && rows.Any(r=>r.FittingKind=="Unknown"))
                    status.Text="Unknown fitting type for source(s): "+string.Join(", ",rows.Where(r=>r.FittingKind=="Unknown").Select(r=>r.ElementId))+". Check IFC Part Type / source names before creation; unrelated families are not offered.";
                else if(fitting && !types.Any(t=>t.Supported&&t.CategoryId==sourceCategoryId&&allowed(t)))
                    status.Text="No loaded family has the required Revit Part Type: "+string.Join(" / ",rows.Select(r=>r.FittingKind).Distinct())+". Load a matching fitting family.";
                if(!final)return;
                finalNote.Text=rows.Count+" selected source(s) · "+policy.SelectedItem+" · "+(MappingSummary?.Invoke()??"0 parameter mapping(s)")+". Confirm target type, level and placement options before Create.";
                string verticalSummary=(string)verticalMode.SelectedItem=="Elevation from Level"?verticalOffset.Text+" mm from level":(string)verticalMode.SelectedItem=="Offset from Host"?verticalOffset.Text+" mm from host":"Follow IFC elevation";
                table.ItemsSource=rows.Select(row=>new{SourceId=row.ElementId,Element=row.Name,Category=categoryName,Family=resolveType(row)==null?"Unresolved":FamilyNameOf(resolveType(row)),Type=resolveType(row)==null?"Unresolved":TypeNameOf(resolveType(row)),Level=resolveLevel(row)?.Label??"Unresolved",VerticalPosition=verticalSummary,TopLevel=resolveType(row)?.PlacementMode=="TwoLevelsBased"?(topLevel.SelectedItem as ReplacementLevelOption)?.Label??"Unresolved":"Not applicable",Rotation=angle.IsEnabled?angle.Text:"Not applicable",Placement=resolveType(row)?.Placement??""}).ToList();
            };
            Action typeChanged=()=> {
                var type=rows.Select(resolveType).FirstOrDefault();systemBox.ItemsSource=(systems??new List<ReplacementTypeOption>()).Where(t=>t.Kind==type?.Kind).ToList();systemBox.IsEnabled=type?.Kind=="Duct"||type?.Kind=="Pipe";if(systemBox.Items.Count==1)systemBox.SelectedIndex=0;
                FieldHost(systemBox).Visibility=systemBox.IsEnabled?Visibility.Visible:Visibility.Collapsed;FieldHost(topLevel).Visibility=type?.PlacementMode=="TwoLevelsBased"?Visibility.Visible:Visibility.Collapsed;
                angle.IsEnabled=type?.Kind=="Family"&&type.PlacementMode!="Adaptive"&&type.PlacementMode!="CurveBased"&&type.PlacementMode!="CurveDrivenStructural";FieldHost(angleSlot).Visibility=angle.IsEnabled?Visibility.Visible:Visibility.Collapsed;
                length.IsEnabled=type!=null&&new[]{"Duct","Pipe","CableTray","Conduit"}.Contains(type.Kind);FieldHost(lengthSlot).Visibility=length.IsEnabled?Visibility.Visible:Visibility.Collapsed;updateVerticalPosition();RefreshConfirmation();
            };
            bool refreshingSelectors=false;
            Action filter=()=> {
                if(refreshingSelectors)return;
                refreshingSelectors=true;
                try
                {
                    string query=search.Text.Trim();
                    var supported=types.Where(t=>sourceCategoryId!=0&&t.CategoryId==sourceCategoryId&&t.Kind=="Family"&&t.Supported&&allowed(t)).ToList();
                    var familyNames=supported.Where(t=>string.IsNullOrEmpty(query)||FamilyNameOf(t).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||TypeNameOf(t).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).Select(FamilyNameOf).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToList();
                    string oldFamily=familyBox.SelectedItem as string;familyBox.ItemsSource=new[]{followFamily}.Concat(familyNames).ToList();familyBox.SelectedItem=oldFamily!=null&&familyBox.Items.Contains(oldFamily)?oldFamily:followFamily;
                    var familySelection=familyBox.SelectedItem as string;
                    var previousType=typeBox.SelectedItem as ReplacementTypeOption;
                    var familyTypes=familySelection==followFamily?new List<ReplacementTypeOption>():supported.Where(t=>string.Equals(FamilyNameOf(t),familySelection,StringComparison.OrdinalIgnoreCase)&& (string.IsNullOrEmpty(query)||FamilyNameOf(t).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||TypeNameOf(t).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
                    typeBox.ItemsSource=new[]{followType}.Concat(familyTypes).ToList();typeBox.SelectedItem=previousType?.Id==0?followType:familyTypes.FirstOrDefault(t=>t.Id==previousType?.Id)??followType;
                    string oldSharedFamily=sharedFamily.SelectedItem as string;sharedFamily.ItemsSource=new[]{followFamily}.Concat(familyNames).ToList();sharedFamily.SelectedItem=oldSharedFamily!=null&&sharedFamily.Items.Contains(oldSharedFamily)?oldSharedFamily:followFamily;
                    string sharedFamilySelection=sharedFamily.SelectedItem as string;var previousShared=sharedType.SelectedItem as ReplacementTypeOption;
                    var sharedTypes=sharedFamilySelection==followFamily?new List<ReplacementTypeOption>():supported.Where(t=>string.Equals(FamilyNameOf(t),sharedFamilySelection,StringComparison.OrdinalIgnoreCase)&&(string.IsNullOrEmpty(query)||FamilyNameOf(t).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||TypeNameOf(t).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
                    sharedType.ItemsSource=new[]{followType}.Concat(sharedTypes).ToList();sharedType.SelectedItem=previousShared?.Id==0?followType:sharedTypes.FirstOrDefault(t=>t.Id==previousShared?.Id)??followType;
                }
                finally{refreshingSelectors=false;}
                typeChanged();
            };
            familyBox.SelectionChanged+=(s,e)=>{if(!refreshingSelectors)filter();};typeBox.SelectionChanged+=(s,e)=>typeChanged();
            sharedFamily.SelectionChanged+=(s,e)=>{if(!refreshingSelectors)filter();};search.TextChanged+=(s,e)=>filter();
            mode.SelectionChanged+=(s,e)=>typeChanged();sharedType.SelectionChanged+=(s,e)=>typeChanged();sharedLevel.SelectionChanged+=(s,e)=>RefreshConfirmation();
            verticalMode.SelectionChanged+=(s,e)=>{if(!updatingVerticalChoices){bool hasOffset=(string)verticalMode.SelectedItem!="Follow IFC";FieldHost(verticalOffsetSlot).Visibility=hasOffset?Visibility.Visible:Visibility.Collapsed;verticalOffset.IsEnabled=hasOffset;RefreshConfirmation();}};verticalOffset.TextChanged+=(s,e)=>RefreshConfirmation();
            foreach(var box in new[]{levelBox,topLevel,systemBox,policy})box.SelectionChanged+=(s,e)=>RefreshConfirmation();
            angle.TextChanged+=(s,e)=>RefreshConfirmation();length.TextChanged+=(s,e)=>RefreshConfirmation();
            confirmationTabs.SelectionChanged+=(s,e)=>{if(e.Source==confirmationTabs)RefreshConfirmation();};
            load.Click+=(s,e)=> {
                var picker=new Microsoft.Win32.OpenFileDialog{Title="Load a family into the host Revit model",Filter="Revit Family (*.rfa)|*.rfa",CheckFileExists=true};
                if(picker.ShowDialog(Window.GetWindow(root)??this)!=true)return;
                try{types=loadFamily(picker.FileName,sourceCategoryId);search.Text="";filter();}catch(Exception ex){status.Text="Could not load family: "+ex.Message;}
            };
            back.Click+=(s,e)=>{if(confirmationTabs.SelectedItem==finalTab){if(RequestSettings!=null)RequestSettings();else confirmationTabs.SelectedItem=setupTab;}else if(BackEmbedded!=null)BackEmbedded();else Close();};
            review.Click+=(s,e)=>{if(RequestReview!=null)RequestReview();else confirmationTabs.SelectedItem=finalTab;};
            create.Click+=(s,e)=> {
                if(confirmationTabs.SelectedItem!=finalTab){status.Text="Open Review & Create before creating.";return;}
                if(!valid()){RefreshConfirmation();return;}
                var type=resolveType(rows[0]);
                Request=new ReplacementRequest{TypeId=type.Id,SourceCategoryId=sourceCategoryId,LevelId=resolveLevel(rows[0]).Id,SourceTypeIds=rows.ToDictionary(row=>row.ElementId,row=>resolveType(row).Id),SourceLevelIds=rows.ToDictionary(row=>row.ElementId,row=>resolveLevel(row).Id),RotationDegrees=angle.IsEnabled?number(angle.Text).Value:0,VerticalPositionMode=(string)verticalMode.SelectedItem,VerticalOffsetMm=(verticalMode.SelectedItem as string)!="Follow IFC"?number(verticalOffset.Text).Value:0,Kind=type.Kind,SystemTypeId=systemBox.IsEnabled?(systemBox.SelectedItem as ReplacementTypeOption)?.Id??0:0,TopLevelId=type.PlacementMode=="TwoLevelsBased"?(topLevel.SelectedItem as ReplacementLevelOption)?.Id??0:0,LengthMm=length.IsEnabled?number(length.Text).Value:0,KeepSuccessful=policy.SelectedIndex==1,SourceIds=rows.Select(row=>row.ElementId).Distinct().ToList()};
                if(SubmitEmbedded!=null)SubmitEmbedded(Request);else DialogResult=true;
            };
            filter();
        }
    }
}
