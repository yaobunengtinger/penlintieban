using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Reflection;
using System.Diagnostics;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using F = System.Windows.Forms;

namespace LT.SprinklerClearance2020
{
 public class App : IExternalApplication
 {
  public Result OnStartup(UIControlledApplication a) {
   var p=a.CreateRibbonPanel("喷头板底距离");
   p.AddItem(new PushButtonData("LTSC.Adjust","检查 / 调整上喷",Assembly.GetExecutingAssembly().Location,typeof(Command).FullName));
   p.AddItem(new PushButtonData("LTSC.Remove","禁用 / 卸载",Assembly.GetExecutingAssembly().Location,typeof(RemoveCommand).FullName));
   return Result.Succeeded;
  }
  public Result OnShutdown(UIControlledApplication a){return Result.Succeeded;}
 }
 [Transaction(TransactionMode.Manual)]
 public class RemoveCommand:IExternalCommand {
  public Result Execute(ExternalCommandData c,ref string m,ElementSet e){
   Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -File \""+Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"Manage.ps1")+"\""){UseShellExecute=true});return Result.Succeeded;
  }
 }
 class Pick:ISelectionFilter {
  public bool AllowElement(Element e){return e is FamilyInstance && e.Category!=null && e.Category.Id.IntegerValue==(int)BuiltInCategory.OST_Sprinklers;}
  public bool AllowReference(Reference r,XYZ p){return false;}
 }
 class LinkPick:ISelectionFilter {
  public bool AllowElement(Element e){return e is RevitLinkInstance && ((RevitLinkInstance)e).GetLinkDocument()!=null;}
  public bool AllowReference(Reference r,XYZ p){return true;}
 }
 class Row {
  public FamilyInstance Head; public Pipe Pipe; public XYZ Point,Bottom; public int Top; public double Target;
  public string 匹配状态{get;set;} public string 移动方向{get;set;} public int 喷头编号{get;set;} public string 族类型{get;set;} public string 楼板{get;set;}
  public string 喷头基准标高_mm{get;set;} public string 板底标高_mm{get;set;} public string 当前距离_mm{get;set;} public string 移动_mm{get;set;} public string 状态{get;set;}
 }
 class Settings:F.Form {
  public F.ComboBox Links=new F.ComboBox{DropDownStyle=F.ComboBoxStyle.DropDownList,Width=470};
  public F.ComboBox Scope=new F.ComboBox{DropDownStyle=F.ComboBoxStyle.DropDownList,Width=470};
  public F.NumericUpDown Gap=Number(100,1,2000),Offset=Number(0,-2000,2000),Range=Number(5000,100,30000);
  public F.CheckBox Confirm=new F.CheckBox{Text="已核实：所选均为上喷，且使用相同的溅水盘高度偏移",AutoSize=true};
  static F.NumericUpDown Number(decimal v,decimal min,decimal max){return new F.NumericUpDown{Minimum=min,Maximum=max,Value=v,DecimalPlaces=1,Width=150};}
  public Settings(List<RevitLinkInstance> links){
   Text="第 3 步：设置距离";Width=560;Height=310;StartPosition=F.FormStartPosition.CenterScreen;
   var flow=new F.FlowLayoutPanel{Dock=F.DockStyle.Fill,FlowDirection=F.FlowDirection.TopDown,WrapContents=false,Padding=new F.Padding(14)};Controls.Add(flow);
   flow.Controls.Add(new F.Label{Text="第 3 步：楼板已选定，请设置距离参数",AutoSize=true});
   Add(flow,"溅水盘到板底竖直距离（mm）",Gap);Add(flow,"溅水盘高于族插入点的距离（mm；低于填负值）",Offset);Add(flow,"从当前溅水盘向上搜索范围（mm）",Range);
   flow.Controls.Add(Confirm);var ok=new F.Button{Text="开始检查",AutoSize=true};ok.Click+=(s,e)=>{if(!Confirm.Checked){F.MessageBox.Show("请先核实喷头方向和溅水盘偏移。不同偏移的族请分批处理。");return;}DialogResult=F.DialogResult.OK;};flow.Controls.Add(ok);
  }
  void Add(F.FlowLayoutPanel p,string label,F.Control c){var panel=new F.FlowLayoutPanel{Width=510,Height=32};panel.Controls.Add(new F.Label{Text=label,Width=345,Height=30});panel.Controls.Add(c);p.Controls.Add(panel);}
 }
 class Preview:F.Form {
  public bool Apply; readonly List<Row> rows; readonly F.DataGridView grid;
  public Preview(List<Row> r,bool finished){rows=r;Text=finished?"调整结果":"检查结果 — 仅处理“可调整”项";Width=1120;Height=600;StartPosition=F.FormStartPosition.CenterScreen;
   grid=new F.DataGridView{Dock=F.DockStyle.Fill,ReadOnly=true,AutoSizeColumnsMode=F.DataGridViewAutoSizeColumnsMode.Fill,DataSource=rows,AllowUserToAddRows=false};Controls.Add(grid);
   var bar=new F.FlowLayoutPanel{Dock=F.DockStyle.Bottom,Height=50};Controls.Add(bar);
   if(!finished){var apply=new F.Button{Text="调整全部可调整项",Width=160};apply.Click+=(s,e)=>{Apply=true;Close();};bar.Controls.Add(apply);}
   var export=new F.Button{Text="导出 CSV",Width=120};export.Click+=(s,e)=>{using(var d=new F.SaveFileDialog{Filter="CSV|*.csv",FileName="喷头板底距离.csv"})if(d.ShowDialog()==F.DialogResult.OK){try{var lines=new List<string>{"喷头编号,族类型,楼板,喷头基准标高_mm,板底标高_mm,当前距离_mm,移动_mm,匹配状态,移动方向,状态"};lines.AddRange(rows.Select(x=>string.Join(",",new[]{x.喷头编号.ToString(),x.族类型,x.楼板,x.喷头基准标高_mm,x.板底标高_mm,x.当前距离_mm,x.移动_mm,x.匹配状态,x.移动方向,x.状态}.Select(Csv))));File.WriteAllLines(d.FileName,lines,new UTF8Encoding(true));}catch(Exception ex){F.MessageBox.Show(ex.Message);}}};bar.Controls.Add(export);
   bar.Controls.Add(new F.Label{Text="关闭窗口取消；单次调整可在 Revit 中撤销。",AutoSize=true});
  }
  static string Csv(string s){s=s??"";if(s.Length>0 && "=+-@".Contains(s[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
 }
 class ProgressWindow:F.Form {
  readonly F.Label status=new F.Label{AutoSize=false,Width=550,Height=110};
  readonly F.ProgressBar bar=new F.ProgressBar{Width=550,Height=24};
  readonly Stopwatch watch=Stopwatch.StartNew();public bool StopRequested;
  public ProgressWindow(){Text="喷头高度调整进度";Width=600;Height=245;StartPosition=F.FormStartPosition.CenterScreen;ControlBox=false;FormBorderStyle=F.FormBorderStyle.FixedDialog;
   var layout=new F.FlowLayoutPanel{Dock=F.DockStyle.Fill,Padding=new F.Padding(15)};Controls.Add(layout);layout.Controls.Add(status);layout.Controls.Add(bar);
   var stop=new F.Button{Text="停止后续调整",Width=160};stop.Click+=(s,e)=>{StopRequested=true;stop.Enabled=false;stop.Text="正在停止…";};layout.Controls.Add(stop);
  }
  public void UpdateProgress(List<Row> rows,List<Row> pending,int done,Row current){
   bar.Maximum=Math.Max(1,pending.Count);bar.Value=done;
   string remaining=done<2?"估算中":TimeSpan.FromSeconds(watch.Elapsed.TotalSeconds/done*(pending.Count-done)).ToString(@"hh\:mm\:ss");
   status.Text="正在调整：喷头 "+current.喷头编号+"  "+current.族类型+"\r\n目标楼板："+current.楼板+"；"+current.移动方向+" "+current.移动_mm+" mm\r\n进度："+done+" / "+pending.Count+"；成功 "+rows.Count(x=>x.状态=="已调整")+"；失败/回退 "+pending.Take(done).Count(x=>x.状态!="已调整")+"；预检跳过/无需调整 "+(rows.Count-pending.Count)+"\r\n已用 "+watch.Elapsed.ToString(@"hh\:mm\:ss")+"；预计剩余 "+remaining;
   // Only pump messages between transactions; the Revit owner is disabled.
   F.Application.DoEvents();
  }
 }
 class WindowOwner:F.IWin32Window {
  public IntPtr Handle{get;private set;}public WindowOwner(IntPtr h){Handle=h;}
  [System.Runtime.InteropServices.DllImport("user32.dll")]public static extern bool EnableWindow(IntPtr h,bool enable);
 } class Warnings:IFailuresPreprocessor {
  public FailureProcessingResult PreprocessFailures(FailuresAccessor a){return a.GetFailureMessages().Count>0?FailureProcessingResult.ProceedWithRollBack:FailureProcessingResult.Continue;}
 }
 // Collect geometry Revit actually submits for the active view, including link display settings.
 class VisibleFloors:IExportContext {
  class Frame {public Document Document;public Transform Transform;}
  readonly Stack<Frame> frames=new Stack<Frame>();readonly Stack<ElementId> elements=new Stack<ElementId>();
  public readonly HashSet<string> Keys=new HashSet<string>();
  public VisibleFloors(Document document){frames.Push(new Frame{Document=document,Transform=Transform.Identity});}
  public static string Key(Element e,Transform t){return e.UniqueId+"|"+string.Join(",",new[]{t.Origin.X,t.Origin.Y,t.Origin.Z,t.BasisX.X,t.BasisX.Y,t.BasisX.Z,t.BasisY.X,t.BasisY.Y,t.BasisY.Z,t.BasisZ.X,t.BasisZ.Y,t.BasisZ.Z}.Select(v=>v.ToString("F6",System.Globalization.CultureInfo.InvariantCulture)));}
  void Mark(){if(elements.Count==0)return;var frame=frames.Peek();var e=frame.Document.GetElement(elements.Peek());if(e is Floor)Keys.Add(Key(e,frame.Transform));}
  public bool Start(){return true;}public void Finish(){}public bool IsCanceled(){return false;}
  public RenderNodeAction OnViewBegin(ViewNode n){return RenderNodeAction.Proceed;}public void OnViewEnd(ElementId id){}
  public RenderNodeAction OnElementBegin(ElementId id){elements.Push(id);return RenderNodeAction.Proceed;}public void OnElementEnd(ElementId id){elements.Pop();}
  public RenderNodeAction OnElementBegin2D(ElementNode n){return OnElementBegin(n.ElementId);}public void OnElementEnd2D(ElementNode n){OnElementEnd(n.ElementId);}
  public RenderNodeAction OnLinkBegin(LinkNode n){frames.Push(new Frame{Document=n.GetDocument(),Transform=frames.Peek().Transform.Multiply(n.GetTransform())});return RenderNodeAction.Proceed;}
  public void OnLinkEnd(LinkNode n){frames.Pop();}
  public RenderNodeAction OnInstanceBegin(InstanceNode n){return RenderNodeAction.Proceed;}public void OnInstanceEnd(InstanceNode n){}
  public RenderNodeAction OnFaceBegin(FaceNode n){return RenderNodeAction.Proceed;}public void OnFaceEnd(FaceNode n){}
  public void OnPolymesh(PolymeshTopology n){Mark();}public void OnMaterial(MaterialNode n){}public void OnRPC(RPCNode n){}public void OnLight(LightNode n){}
  public RenderNodeAction OnFaceEdge2D(FaceEdgeNode n){Mark();return RenderNodeAction.Proceed;}
  public RenderNodeAction OnFaceSilhouette2D(FaceSilhouetteNode n){Mark();return RenderNodeAction.Proceed;}
  public RenderNodeAction OnCurve(CurveNode n){Mark();return RenderNodeAction.Proceed;}public RenderNodeAction OnPolyline(PolylineNode n){Mark();return RenderNodeAction.Proceed;}
  public void OnLineSegment(Autodesk.Revit.DB.LineSegment n){Mark();}public void OnPolylineSegments(PolylineSegments n){Mark();}public void OnText(TextNode n){}
 } class VisibleFloors2D:VisibleFloors,IExportContext2D,IExportContextBase {
  public VisibleFloors2D(Document document):base(document){}
 }
 class FloorGeometry {
  public string VisibilityKey; public string Label; public double Bottom; public Transform ToHost; public List<PlanarFace> Footprints=new List<PlanarFace>();
 }
 [Transaction(TransactionMode.Manual)]
 public class Command:IExternalCommand {
  const double Mm=304.8; const double Tol=2.0/Mm;
  public Result Execute(ExternalCommandData data,ref string message,ElementSet elements){
   var ui=data.Application.ActiveUIDocument;if(ui==null)return Result.Cancelled;var doc=ui.Document;
   try{
    var links=new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>().Where(l=>l.GetLinkDocument()!=null).ToList();
    if(links.Count==0){TaskDialog.Show("喷头板底距离","没有已加载的土建链接。");return Result.Cancelled;}
    var heads=ui.Selection.GetElementIds().Select(doc.GetElement).OfType<FamilyInstance>().Where(h=>new Pick().AllowElement(h)).ToList();
    if(heads.Count==0)heads=ui.Selection.PickObjects(ObjectType.Element,new Pick(),"请选择上喷喷头，完成后点击完成").Select(r=>doc.GetElement(r) as FamilyInstance).ToList();
    if(heads.Count==0)return Result.Cancelled;
    var matching=new TaskDialog("楼板匹配方式");matching.MainInstruction="选择调整模式";
    matching.AddCommandLink(TaskDialogCommandLinkId.CommandLink1,"自动匹配最近上方楼板（原模式）");
    matching.AddCommandLink(TaskDialogCommandLinkId.CommandLink2,"指定一块目标楼板，允许上移或下移");matching.AddCommandLink(TaskDialogCommandLinkId.CommandLink3,"按平面位置匹配多块楼板，允许上下调整");matching.CommonButtons=TaskDialogCommonButtons.Cancel;
    var matchingResult=matching.Show();if(matchingResult==TaskDialogResult.Cancel)return Result.Cancelled;
    bool specified=matchingResult==TaskDialogResult.CommandLink2;
    bool spatial=matchingResult==TaskDialogResult.CommandLink3;
    var choose=new TaskDialog("第 2 步：选择楼板");choose.MainInstruction="已选择 "+heads.Count+" 个喷头。请选择楼板范围";
    choose.AddCommandLink(TaskDialogCommandLinkId.CommandLink1,"点选链接内的楼板，可连续选择多个");
    choose.AddCommandLink(TaskDialogCommandLinkId.CommandLink2,"平面视图框选可见楼板（完整框入）");
    choose.AddCommandLink(TaskDialogCommandLinkId.CommandLink4,"正交三维视图框选可见楼板（完整框入）");
    choose.AddCommandLink(TaskDialogCommandLinkId.CommandLink3,"读取全部已加载链接中的楼板");choose.CommonButtons=TaskDialogCommonButtons.Cancel;
    var mode=specified?TaskDialogResult.CommandLink1:choose.Show();if(mode==TaskDialogResult.Cancel)return Result.Cancelled;
     var floors=new List<FloorGeometry>();
     if(mode==TaskDialogResult.CommandLink1){
      IList<Reference> references=specified?new List<Reference>{ui.Selection.PickObject(ObjectType.LinkedElement,new LinkPick(),"请选择一块目标楼板：本批喷头均调整至该板底以下指定距离")}:ui.Selection.PickObjects(ObjectType.LinkedElement,new LinkPick(),"点选链接内的楼板实体，可选多个；完成后点击完成（必要时按 Tab 切换）");
      var seen=new HashSet<string>();
      foreach(var reference in references){
       var instance=doc.GetElement(reference.ElementId) as RevitLinkInstance;
       var linked=instance==null?null:instance.GetLinkDocument();
       var element=linked==null?null:linked.GetElement(reference.LinkedElementId);
       if(element==null || !seen.Add(instance.Id.IntegerValue+":"+element.Id.IntegerValue))continue;
       AddElevation(element,instance.GetTransform(),instance.Name,floors);
      }
     }else{
      foreach(var selected in links)ReadFloors(selected.GetLinkDocument(),selected.GetTransform(),selected.Name,floors,new HashSet<Document>());
      if(mode==TaskDialogResult.CommandLink2 || mode==TaskDialogResult.CommandLink4){
       var view3d=doc.ActiveView as View3D;
       if((mode==TaskDialogResult.CommandLink2 && !(doc.ActiveView is ViewPlan)) || (mode==TaskDialogResult.CommandLink4 && (view3d==null || view3d.IsPerspective))){TaskDialog.Show("请选择平面或正交三维视图","框选支持平面视图及正交三维视图，请将透视三维切换为正交后再操作。");return Result.Cancelled;}
       VisibleFloors visibility=view3d!=null?new VisibleFloors(doc):new VisibleFloors2D(doc);
              try{
        using(var exporter=new CustomExporter(doc,visibility)){
         exporter.IncludeGeometricObjects=true;exporter.ShouldStopOnError=true;
         if(view3d!=null)exporter.Export(view3d);else exporter.Export(doc.ActiveView);
        }
       }catch(Autodesk.Revit.Exceptions.ArgumentException ex){TaskDialog.Show("当前视图无法读取","无法读取当前视图的可见楼板。没有修改模型，也未改用全模型选择。请确认使用非模板正交三维或平面视图。\n详细原因："+ex.Message);return Result.Cancelled;}
       floors=floors.Where(f=>visibility.Keys.Contains(f.VisibilityKey)).ToList();
       var selectedFloors=new List<FloorGeometry>();
       do{
        var box=ui.Selection.PickBox(PickBoxStyle.Enclosing,"拖动矩形，完整框入需要匹配的楼板");
        foreach(var f in floors.Where(f=>InBox(f,box,doc.ActiveView)))if(!selectedFloors.Contains(f))selectedFloors.Add(f);
       }while(TaskDialog.Show("框选楼板","累计选择 "+selectedFloors.Count+" 块有效水平楼板。是否继续添加框选区域？",TaskDialogCommonButtons.Yes|TaskDialogCommonButtons.No)==TaskDialogResult.Yes);
       floors=selectedFloors;
      }
     }
     if(specified && floors.Count!=1){TaskDialog.Show("目标楼板无效","指定模式必须读取到一块水平原生楼板，请重新选择。没有修改模型。");return Result.Cancelled;}
     if(floors.Count==0){TaskDialog.Show("未读取到楼板","所选链接及已加载的嵌套链接中没有读取到楼板实体。请确认选择的是包含楼板的土建链接，且楼板不是 CAD 或常规模型。没有修改模型。");return Result.Cancelled;}
    using(var s=new Settings(links)){
     if(s.ShowDialog()!=F.DialogResult.OK)return Result.Cancelled;
     double gap=(double)s.Gap.Value/Mm,offset=(double)s.Offset.Value/Mm,range=(double)s.Range.Value/Mm;
     if(TaskDialog.Show("标高模式确认",spatial?"按楼板实际底面轮廓及洞口匹配平面位置，允许上下调整；多块楼板覆盖时取最低板底标高；距板边 2mm 内仍跳过。请审核预览。是否继续？":specified?"本批喷头均以指定楼板为目标，允许向下调整。距离列为板底标高减溅水盘标高，负数表示溅水盘高于板底；移动量负数表示下移。请确认喷头均对应这块楼板。是否继续？":"本模式按所选楼板的最近上方板底标高匹配，不检查楼板是否覆盖喷头平面位置。请只选择本批喷头对应的同一区域楼板；不同区域、降板请分批。标高统一显示为主模型内部原点基准。是否继续？",TaskDialogCommonButtons.Yes|TaskDialogCommonButtons.No)!=TaskDialogResult.Yes)return Result.Cancelled;
     var rows=heads.Select(h=>Check(doc,h,floors,gap,offset,range,specified,spatial)).ToList();
     using(var preview=new Preview(rows,false)){preview.ShowDialog();if(!preview.Apply)return Result.Succeeded;}
     var pending=rows.Where(x=>x.状态=="可调整").ToList();int completed=0;
     var owner=new WindowOwner(data.Application.MainWindowHandle);
     using(var progress=new ProgressWindow()){
     progress.Show(owner);WindowOwner.EnableWindow(owner.Handle,false);
     try{
     using(var group=new TransactionGroup(doc,"上喷板底距离调整")){
      group.Start();foreach(var r in pending){
       progress.UpdateProgress(rows,pending,completed,r);if(progress.StopRequested)break;
       using(var tx=new Transaction(doc,"调整喷头 "+r.喷头编号)){
        tx.Start();tx.SetFailureHandlingOptions(tx.GetFailureHandlingOptions().SetFailuresPreprocessor(new Warnings()).SetClearAfterRollback(true));
        try{
         var lowerBefore=Ends(r.Pipe).OrderBy(c=>c.Origin.DistanceTo(r.Bottom)).First();
         var neighbors=lowerBefore.AllRefs.Cast<Connector>().Where(c=>c.Owner.Id!=r.Pipe.Id && c.ConnectorType==ConnectorType.End).ToList();
         var neighborIds=neighbors.Select(c=>c.Owner.Id.IntegerValue).OrderBy(x=>x).ToArray();
         var neighborPositions=neighbors.Select(c=>c.Owner.Id.IntegerValue).Distinct().ToDictionary(id=>id,id=>Positions(doc.GetElement(new ElementId(id))).ToList());
         var neighborConnectors=neighbors.Select(c=>new {OwnerId=c.Owner.Id.IntegerValue,PortId=c.Id}).ToList();
         var delta=new XYZ(0,0,r.Target-r.Point.Z);var sc=Connectors(r.Head).Single();var pc=Ends(r.Pipe).Single(x=>x.IsConnectedTo(sc));
         sc.DisconnectFrom(pc);
         foreach(var neighbor in neighbors)lowerBefore.DisconnectFrom(neighbor);
         ElementTransformUtils.MoveElement(doc,r.Head.Id,delta);
         var old=((LocationCurve)r.Pipe.Location).Curve;var moved=old.GetEndPoint(r.Top)+delta;
         ((LocationCurve)r.Pipe.Location).Curve=r.Top==0?Line.CreateBound(moved,r.Bottom):Line.CreateBound(r.Bottom,moved);
         doc.Regenerate();sc=Connectors(r.Head).Single();pc=Ends(r.Pipe).OrderBy(x=>x.Origin.DistanceTo(sc.Origin)).First();pc.ConnectTo(sc);doc.Regenerate();
         if(!pc.IsConnectedTo(sc) || Math.Abs(((LocationPoint)r.Head.Location).Point.Z-r.Target)>Tol)throw new Exception("位置或连接验证失败");
         var now=(Line)((LocationCurve)r.Pipe.Location).Curve;
         if(Math.Min(now.GetEndPoint(0).DistanceTo(r.Bottom),now.GetEndPoint(1).DistanceTo(r.Bottom))>0.1/Mm)throw new Exception("短管下端位置改变");
         var lowerAfter=Ends(r.Pipe).OrderBy(c=>c.Origin.DistanceTo(r.Bottom)).First();
         foreach(var port in neighborConnectors){
          var ownerElement=doc.GetElement(new ElementId(port.OwnerId));
          var family=ownerElement as FamilyInstance;var curve=ownerElement as MEPCurve;
          var manager=family!=null && family.MEPModel!=null?family.MEPModel.ConnectorManager:curve!=null?curve.ConnectorManager:null;
          if(manager==null)throw new Exception("无法恢复短管下端连接");
          var connector=manager.Lookup(port.PortId);
          if(connector==null || connector.Origin.DistanceTo(lowerAfter.Origin)>0.1/Mm)throw new Exception("下端连接口位置不一致");
          lowerAfter.ConnectTo(connector);
         }
         doc.Regenerate();lowerAfter=Ends(r.Pipe).OrderBy(c=>c.Origin.DistanceTo(r.Bottom)).First();
         var after=lowerAfter.AllRefs.Cast<Connector>().Where(c=>c.Owner.Id!=r.Pipe.Id && c.ConnectorType==ConnectorType.End).ToList();
         if(!neighborIds.SequenceEqual(after.Select(c=>c.Owner.Id.IntegerValue).OrderBy(x=>x)))throw new Exception("短管下端连接改变");
         foreach(var entry in neighborPositions){
          var current=Positions(doc.GetElement(new ElementId(entry.Key))).ToList();
          if(!SamePositions(entry.Value,current,0.1/Mm))throw new Exception("相邻构件 "+entry.Key+" 位置或连接口改变，已回退");
         }
         var measured=Check(doc,r.Head,floors,gap,offset,range+Math.Abs(delta.Z),specified,spatial);
         if(measured.状态!="已满足")throw new Exception("调整后板底距离验证失败");
         r.状态=tx.Commit()==TransactionStatus.Committed?"已调整":"失败：Revit 警告或约束，已回退";
        }catch(Exception ex){if(tx.GetStatus()==TransactionStatus.Started)tx.RollBack();r.状态="已回退："+ex.Message;}
       }
       completed++;progress.UpdateProgress(rows,pending,completed,r);
      }group.Assimilate();
     }
     foreach(var unprocessed in pending.Where(x=>x.状态=="可调整"))unprocessed.状态="未处理：用户停止";
     }finally{WindowOwner.EnableWindow(owner.Handle,true);progress.Close();}
     }
     using(var results=new Preview(rows,true))results.ShowDialog();
    }return Result.Succeeded;
   }catch(Autodesk.Revit.Exceptions.OperationCanceledException){return Result.Cancelled;}catch(Exception ex){message=ex.ToString();return Result.Failed;}
  }
  static IEnumerable<Solid> Solids(GeometryElement g){if(g==null)yield break;foreach(GeometryObject o in g){var s=o as Solid;if(s!=null && s.Faces.Size>0)yield return s;var i=o as GeometryInstance;if(i!=null)foreach(var nested in Solids(i.GetInstanceGeometry()))yield return nested;}}
  static void ReadFloors(Document d,Transform toHost,string path,List<FloorGeometry> result,HashSet<Document> ancestors){
   if(!ancestors.Add(d))return;
   try{
    foreach(var floor in new FilteredElementCollector(d).OfCategory(BuiltInCategory.OST_Floors).WhereElementIsNotElementType())
     AddElevation(floor,toHost,path,result);
    foreach(RevitLinkInstance child in new FilteredElementCollector(d).OfClass(typeof(RevitLinkInstance))){var linked=child.GetLinkDocument();if(linked!=null)ReadFloors(linked,toHost.Multiply(child.GetTransform()),path+" / "+child.Name,result,ancestors);}
   }finally{ancestors.Remove(d);}
  }
  static bool InBox(FloorGeometry floor,PickedBox box,View view){
   var right=view.RightDirection;var up=view.UpDirection;
   var first=new XYZ(box.Min.DotProduct(right),box.Min.DotProduct(up),0);
   var second=new XYZ(box.Max.DotProduct(right),box.Max.DotProduct(up),0);
   double minX=Math.Min(first.X,second.X),maxX=Math.Max(first.X,second.X);
   double minY=Math.Min(first.Y,second.Y),maxY=Math.Max(first.Y,second.Y);
   bool any=false;
   foreach(var face in floor.Footprints)foreach(EdgeArray loop in face.EdgeLoops)foreach(Edge edge in loop){
    // Curved outlines are sampled using the Revit curve tessellation.
    var curve=edge.AsCurve();var points=curve is Line?new List<XYZ>{curve.GetEndPoint(0),curve.GetEndPoint(1)}:curve.Tessellate().ToList();
    foreach(var p in points){any=true;var host=floor.ToHost.OfPoint(p);double x=host.DotProduct(right),y=host.DotProduct(up);if(x<minX || x>maxX || y<minY || y>maxY)return false;}
   }
   return any;
  }  static void AddElevation(Element element,Transform toHost,string path,List<FloorGeometry> result){
   var floor=element as Floor;if(floor==null)return;
   if(toHost.BasisZ.DotProduct(XYZ.BasisZ)<0.999999)return;
   var level=element.Document.GetElement(floor.LevelId) as Level;
   var height=floor.get_Parameter(BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM);
   var thickness=floor.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM);
   if(thickness==null || !thickness.HasValue)thickness=floor.FloorType.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM);
   if(level==null || height==null || thickness==null || !height.HasValue || !thickness.HasValue || thickness.AsDouble()<=0)return;
   // Only uniform horizontal floors can use one level-derived elevation.
   bool horizontal=false;var footprints=new List<PlanarFace>();
   foreach(var solid in Solids(floor.get_Geometry(new Options{DetailLevel=ViewDetailLevel.Fine})))foreach(Face face in solid.Faces){
    var box=face.GetBoundingBox();var normal=face.ComputeNormal((box.Min+box.Max)*0.5);
    if(normal.Z < -0.001){if(normal.Z > -0.999999)return;horizontal=true;var planar=face as PlanarFace;if(planar==null)return;footprints.Add(planar);}
   }
   if(!horizontal)return;
   double bottom=level.ProjectElevation+height.AsDouble()-thickness.AsDouble();
   result.Add(new FloorGeometry{VisibilityKey=VisibleFloors.Key(floor,toHost),Label=path+" / "+floor.Id.IntegerValue,Bottom=toHost.OfPoint(new XYZ(0,0,bottom)).Z,ToHost=toHost,Footprints=footprints});
  }  static IEnumerable<XYZ> Positions(Element e){var p=e.Location as LocationPoint;if(p!=null)yield return p.Point;var c=e.Location as LocationCurve;if(c!=null){yield return c.Curve.GetEndPoint(0);yield return c.Curve.GetEndPoint(1);}var f=e as FamilyInstance;if(f!=null && f.MEPModel!=null)foreach(Connector k in f.MEPModel.ConnectorManager.Connectors)yield return k.Origin;}
  static bool SamePositions(List<XYZ> before,List<XYZ> after,double tolerance){
   if(before.Count!=after.Count)return false;var remaining=new List<XYZ>(after);
   foreach(var point in before){int index=remaining.FindIndex(p=>p.DistanceTo(point)<=tolerance);if(index<0)return false;remaining.RemoveAt(index);}return true;
  }  static List<Connector> Connectors(FamilyInstance h){return h.MEPModel==null?new List<Connector>():h.MEPModel.ConnectorManager.Connectors.Cast<Connector>().Where(c=>c.ConnectorType==ConnectorType.End).ToList();}
  static List<Connector> Ends(Pipe p){return p.ConnectorManager.Connectors.Cast<Connector>().Where(c=>c.ConnectorType==ConnectorType.End).ToList();}
  static bool Editable(Document d,Element e){return !e.Pinned && e.GroupId==ElementId.InvalidElementId && (!d.IsWorkshared || WorksharingUtils.GetCheckoutStatus(d,e.Id)!=CheckoutStatus.OwnedByOtherUser);}
  static Row Check(Document doc,FamilyInstance h,List<FloorGeometry> floors,double gap,double offset,double range,bool specified,bool spatial){
   var r=new Row{Head=h,喷头编号=h.Id.IntegerValue,族类型=h.Symbol.FamilyName+" : "+h.Name,状态="待检查"};
   try{
    var loc=h.Location as LocationPoint;if(loc==null)throw new Exception("没有点定位");r.Point=loc.Point;
    XYZ origin=r.Point+new XYZ(0,0,offset);double nearest=double.MaxValue;string floorId=null;
    var transform=h.GetTransform();if(transform.BasisZ.DotProduct(XYZ.BasisZ)<0.999999)throw new Exception("族局部 Z 轴未竖直向上，偏移基准需人工复核");
    var candidates=floors;int coverageCount=0;
    if(spatial){
     bool boundary=false; candidates=new List<FloorGeometry>();
     foreach(var candidate in floors){
      var local=candidate.ToHost.Inverse.OfPoint(origin);bool covered=false;
      foreach(var face in candidate.Footprints){
       var projection=face.Project(local);if(projection==null)continue;
       foreach(EdgeArray loop in face.EdgeLoops)foreach(Edge edge in loop){var closest=edge.AsCurve().Project(projection.XYZPoint);if(closest!=null && closest.XYZPoint.DistanceTo(projection.XYZPoint)<=Tol)boundary=true;}
       if(face.IsInside(projection.UVPoint))covered=true;
      }
      if(covered)candidates.Add(candidate);
     }
     if(boundary)throw new Exception("距楼板边界或洞口边界不足 2mm，需人工复核");
     if(candidates.Count==0)throw new Exception("平面位置未被所选楼板覆盖（可能位于洞口）");
     coverageCount=candidates.Count;
     candidates=candidates.OrderBy(f=>f.Bottom).ThenBy(f=>f.Label,StringComparer.Ordinal).Take(1).ToList();
    }
    foreach(var floor in candidates){
     double distance=floor.Bottom-origin.Z;
     if(specified || spatial || (distance>=0 && distance<=range && distance<nearest)){nearest=distance;floorId=floor.Label;}
    }    if(floorId==null)throw new Exception("所选楼板中没有板底标高高于喷头且位于搜索范围内的水平楼板");
    r.匹配状态=spatial?(coverageCount>1?"多板覆盖（"+coverageCount+"），取最低板底":"平面唯一匹配"):specified?"指定楼板":"最近上方标高";r.移动方向=Math.Abs(nearest-gap)<=Tol?"无需移动":nearest-gap>0?"上移":"下移";r.喷头基准标高_mm=(origin.Z*Mm).ToString("F1");r.板底标高_mm=((origin.Z+nearest)*Mm).ToString("F1");r.楼板=floorId;r.当前距离_mm=(nearest*Mm).ToString("F1");r.Target=r.Point.Z+nearest-gap;r.移动_mm=((nearest-gap)*Mm).ToString("F1");
    if(Math.Abs(nearest-gap)<=Tol){r.状态="已满足";return r;}
    if(!Editable(doc,h)||h.Host!=null || h.Symbol.Family.FamilyPlacementType!=FamilyPlacementType.OneLevelBased)throw new Exception("喷头受宿主、组、锁定或所有权限制");
    if(h.GetSubComponentIds().Count>0 || h.SuperComponent!=null)throw new Exception("嵌套喷头需人工复核");
    var hc=Connectors(h);if(hc.Count!=1)throw new Exception("仅支持单连接口喷头");
    var attached=hc[0].AllRefs.Cast<Connector>().Where(c=>c.Owner.Id!=h.Id && c.ConnectorType==ConnectorType.End).ToList();
    if(attached.Count!=1 || !(attached[0].Owner is Pipe))throw new Exception("仅支持直接连接竖直短管的喷头");
    var p=(Pipe)attached[0].Owner;r.Pipe=p;if(!Editable(doc,p))throw new Exception("短管不可编辑");
    var line=((LocationCurve)p.Location).Curve as Line;if(line==null)throw new Exception("短管不是直线");
    XYZ a=line.GetEndPoint(0),b=line.GetEndPoint(1);if(Math.Abs(line.Direction.Z)<0.999999)throw new Exception("短管不竖直");
    r.Top=a.Z>b.Z?0:1;r.Bottom=line.GetEndPoint(1-r.Top);
    if(attached[0].Origin.DistanceTo(line.GetEndPoint(r.Top))>1/Mm)throw new Exception("喷头不在短管顶部");
    var lower=Ends(p).OrderBy(c=>c.Origin.DistanceTo(r.Bottom)).First();if(!lower.IsConnected)throw new Exception("短管下端未连接");
    var targetEnd=line.GetEndPoint(r.Top)+new XYZ(0,0,r.Target-r.Point.Z);
    double targetLength=targetEnd.DistanceTo(r.Bottom);
    double minimumLength=Math.Max(doc.Application.ShortCurveTolerance,0.1/Mm);
    if(targetLength<=minimumLength)throw new Exception("目标管段长度 "+(targetLength*Mm).ToString("F2")+"mm 不满足 Revit 曲线长度容差 "+(minimumLength*Mm).ToString("F2")+"mm");
    if(targetEnd.Z<=r.Bottom.Z)throw new Exception("目标喷头连接端低于固定支管连接端，无法仅缩短现有上喷短管（目标高差 "+((targetEnd.Z-r.Bottom.Z)*Mm).ToString("F1")+"mm）");
    r.状态="可调整";
   }catch(Exception ex){r.状态="跳过："+ex.Message;}return r;
  }
 }
}
