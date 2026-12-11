using System;using System.IO;using System.Linq;using System.Reflection;using System.Collections.Generic;using System.Collections.Concurrent;using System.Runtime.Serialization;using System.IO.Compression;using System.Xml.Linq;
using BhModule.Community.Pathing.State;using BhModule.Community.Pathing.Utility;using BhModule.Community.Pathing.Behavior;using BhModule.Community.Pathing.Entity;using BhModule.Community.Pathing.Entity.Effects;using Blish_HUD.Settings;using Gw2Sharp.WebApi.V2.Models;using PathingCategory=TmfLib.Model.Category;using TmfLib.Model;using TmfLib.Loading;
namespace BhModule.Community.Pathing {
class StubState:IPackState {
public PathingModule Module => default;
public ModuleSettings UserConfiguration { get; set; }
public int CurrentMapId => default;
public PathingCategory RootCategory { get; set; }
public MarkerEffect SharedMarkerEffect => default;
public TrailEffect SharedTrailEffect => default;
public BehaviorStates BehaviorStates { get; set; }
public AchievementStates AchievementStates { get; set; }
public RaidStates RaidStates => default;
public CategoryStates CategoryStates {get;set;}
public MapStates MapStates => default;
public UserResourceStates UserResourceStates => default;
public UiStates UiStates => default;
public CachedMumbleStates CachedMumbleStates => default;
public KvStates KvStates => default;
public SafeList<IPathingEntity> Entities => default;
}


// Headless entity for filter tests. The production renderer requires a live Blish graphics device.
public class ReplayProbe:PathingEntity {
 public bool InvertBehavior;public float ResetLength=10;
 public ReplayProbe(IPackState state,PathingCategory category,TmfLib.Pack pack):base(state,new PathableSource(TmfLib.Model.PathableKind.Marker,category,1,BhModule.Community.Pathing.Content.PackResourceManager.For(pack),null)){}
 public override float TriggerRange{get;set;}public override float DrawOrder=>0;
 public override bool IsVisibleOnMap()=>true;
 public override MonoGame.Extended.RectangleF? RenderToMiniMap(Microsoft.Xna.Framework.Graphics.SpriteBatch b,Microsoft.Xna.Framework.Rectangle r,double x,double y,double z,float o)=>null;
 public override void Render(Microsoft.Xna.Framework.Graphics.GraphicsDevice g,Blish_HUD.Entities.IWorld w,Blish_HUD.Entities.ICamera c){}
 public override void HandleBehavior(){}
}
class ReplayNativeTests {
 static string dir;static int checks;
 static void Check(bool b,string m){if(!b)throw new Exception(m);checks++;}
 static void Set(object o,string name,object value){for(var t=o.GetType();t!=null;t=t.BaseType){var f=t.GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);if(f!=null){f.SetValue(o,value);return;}}throw new Exception("Unknown fixture field "+name);}
 static Assembly Resolve(object sender,ResolveEventArgs e){var n=new AssemblyName(e.Name).Name;var f=n=="Pathing"?Path.Combine(dir,"Pathing.dll"):Directory.GetFiles(Path.Combine(dir,"references")).FirstOrDefault(p=>Path.GetFileNameWithoutExtension(p).Equals(n,StringComparison.OrdinalIgnoreCase));return f==null?null:Assembly.LoadFrom(f);}
 static int Main(string[] args){dir=Path.GetFullPath(args[0]);AppDomain.CurrentDomain.AssemblyResolve+=Resolve;try{Run(Path.GetFullPath(args[1]));Console.WriteLine("PASS "+checks+" replay isolation, real filters, restoration and pack integration assertions");return 0;}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
 static TmfLib.Pack Pack(string path,string xml){if(System.IO.File.Exists(path))System.IO.File.Delete(path);using(var z=ZipFile.Open(path,ZipArchiveMode.Create))using(var w=new StreamWriter(z.CreateEntry("categories.xml").Open()))w.Write("<OverlayData>"+xml+"</OverlayData>");var options=new PackLoadOptions{UseBinaryIndex=false};options.VendorPrefixes.Add("bh-");var p=TmfLib.Pack.FromArchive(path,options);p.LoadIndex();if(p.Error!=null)throw p.Error;return p;}
 static ReplayProbe Marker(StubState state,PathingCategory category,object pack,Guid id){var m=new ReplayProbe(state,category,(TmfLib.Pack)pack);m.Guid=id;return m;}
 static StubState State(PathingCategory root){var s=new StubState{RootCategory=root,AchievementStates=new AchievementStates(null)};s.UserConfiguration=(ModuleSettings)FormatterServices.GetUninitializedObject(typeof(ModuleSettings));Set(s.UserConfiguration,"<PackOrganizeCompletedAchievements>k__BackingField",Activator.CreateInstance(typeof(SettingEntry<bool>),BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{true},null));Set(s.AchievementStates,"_completionDataAvailable",true);s.BehaviorStates=(BehaviorStates)FormatterServices.GetUninitializedObject(typeof(BehaviorStates));foreach(var field in new[]{"_hiddenUntilMapChange","_hiddenUntilTimer","_hiddenInShard","_timerMetadata"}){var f=typeof(BehaviorStates).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic);f.SetValue(s.BehaviorStates,Activator.CreateInstance(f.FieldType));}return s;}
 static void Run(string packs){
  var ledger=new ReplayLedger();var a=new object();var b=new object();ledger.Start(a,"pack.route");Check(ledger.Active(a,"pack.route.one"),"Descendant included");Check(!ledger.Active(a,"pack.route2.one"),"Namespace separator prevents prefix collision");Check(!ledger.Active(b,"pack.route.one"),"Pack identity isolated");ledger.Consume(a,"pack.route.one","same");Check(ledger.Hidden(a,"pack.route.one","same"),"Replay interaction hides marker");Check(!ledger.Hidden(a,"pack.route.two","same"),"Reused GUID outside category remains visible");Check(!ledger.Hidden(b,"pack.route.one","same"),"Reused GUID outside pack remains visible");
  ledger.Start(a,"pack.other");ledger.Consume(a,"pack.other","keep");ledger.Start(a,"pack.route");Check(!ledger.Hidden(a,"pack.route.one","same"),"Restart resets selected overlay");Check(ledger.Hidden(a,"pack.other","keep"),"Restart keeps other route progress");
  ledger.Consume(a,"pack.route.two","two");ledger.Start(a,"pack.route.one");ledger.Consume(a,"pack.route.one","one");ledger.Stop(a,"pack.route.one");Check(!ledger.Active(a,"pack.route.one.sub"),"Stopping child does not fall back into parent replay");Check(ledger.Active(a,"pack.route.two")&&ledger.Hidden(a,"pack.route.two","two"),"Sibling replay remains active and retains progress");
  ledger.Start(a,"pack.route.one");Check(ledger.Active(a,"pack.route.one"),"Stopped child can restart independently");ledger.SetVisible(a,"pack.route.one",a,"pack.route.one.child",false);Check(!ledger.Visible(a,"pack.route.one.child.deep"),"Local hide affects descendants");Check(ledger.Visible(a,"pack.route.two"),"Local hide cannot hide sibling");Check(!ledger.SetVisible(a,"pack.route.one",a,"pack.other",false),"Cross-route show/hide rejected");Check(!ledger.SetVisible(a,"pack.route.one",b,"pack.route.one",false),"Cross-pack show/hide rejected");
  ledger.Stop(a,"pack.route");Check(!ledger.Active(a,"pack.route.one")&&ledger.Active(a,"pack.other"),"Returning to normal targets only chosen branch");
  var pa=Pack(Path.Combine(dir,"replay-a.taco"),"<MarkerCategory name=\"aa\" displayname=\"Pack A\"><MarkerCategory name=\"route\" displayname=\"Route\" completion-track=\"true\" achievementid=\"156\"><MarkerCategory name=\"one\" displayname=\"One\"/><MarkerCategory name=\"two\" displayname=\"Two\"/></MarkerCategory><MarkerCategory name=\"route2\" displayname=\"Route2\"/></MarkerCategory>");
  var pb=Pack(Path.Combine(dir,"replay-b.taco"),"<MarkerCategory name=\"bb\" displayname=\"Pack B\"><MarkerCategory name=\"route\" displayname=\"Other route\"/></MarkerCategory>");
  var index=CategoryIndex.Build(new[]{(pa,pa.Categories),(pb,pb.Categories)});var state=State(index.Root);var route=index.Find("aa.route");var one=index.Find("aa.route.one");var two=index.Find("aa.route.two");var id=Guid.NewGuid();var marker=Marker(state,one,pa,id);var sibling=Marker(state,two,pa,id);var otherPack=Marker(state,one,pb,id);
  state.BehaviorStates.AddFilteredBehavior(StandardPathableBehavior.OnlyVisibleBeforeActivation,id);
  var behavior=new BhModule.Community.Pathing.Behavior.Filter.ProbeStandardBehaviorFilter(StandardPathableBehavior.OnlyVisibleBeforeActivation,marker,state);marker.Behaviors.Add(behavior);
  var siblingFilter=new BhModule.Community.Pathing.Behavior.Filter.ProbeStandardBehaviorFilter(StandardPathableBehavior.OnlyVisibleBeforeActivation,sibling,state);var otherFilter=new BhModule.Community.Pathing.Behavior.Filter.ProbeStandardBehaviorFilter(StandardPathableBehavior.OnlyVisibleBeforeActivation,otherPack,state);
  Check(behavior.IsFiltered(),"Real original hidden GUID read");
  var original=(ConcurrentDictionary<int,AchievementStatus>)typeof(AchievementStates).GetField("_achievementStates",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(state.AchievementStates);original[156]=new AchievementStatus(new AccountAchievement{Id=156,Done=true});
  var achievement=new BhModule.Community.Pathing.Behavior.Filter.AchievementFilter(156,-1,marker,state);Check(achievement.IsFiltered(),"Real completed achievement originally hides marker");Check(CompletionUtil.IsCompleted(route,state),"Real completed route originally archived");
  ReplayMode.For(state).Start(pa,"aa.route");Check(!behavior.IsFiltered()&&!achievement.IsFiltered(),"Replay overrides original timers and API achievement filters");Check(!CompletionUtil.IsCompleted(route,state),"Replay removes chosen route from completed-only view");Check(!siblingFilter.IsFiltered()&&otherFilter.IsFiltered(),"Same GUID remains isolated across actual pack identity");
  behavior.Interact(false);Check(behavior.IsFiltered(),"Real marker interaction consumes replay overlay");Check(!siblingFilter.IsFiltered(),"Real sibling with same GUID is untouched");Check(state.BehaviorStates.IsBehaviorHidden(StandardPathableBehavior.OnlyVisibleBeforeActivation,id),"Real timer history not erased by replay");Check(state.AchievementStates.GetCompletedStatus(156)==true,"Real achievement status unchanged");
  ReplayMode.For(state).Start(pa,"aa.route.one");Check(!behavior.IsFiltered(),"Restart selected nested route clears its temporary progress");
  ReplayMode.Reset(state,marker,new[]{id});Check(state.BehaviorStates.IsBehaviorHidden(StandardPathableBehavior.OnlyVisibleBeforeActivation,id),"Replay ResetGuid adapter cannot clear original persisted history");
  var outside=index.Find("aa.route2");ReplayMode.Show(state,marker,outside,false);Check(!ReplayMode.For(state).Active(pa,"aa.route2"),"Cross-branch modifier never enables another replay scope");
  ReplayMode.For(state).Stop(pa,"aa.route");Check(behavior.IsFiltered()&&achievement.IsFiltered()&&CompletionUtil.IsCompleted(route,state),"Leaving replay restores exact original filters and classification");
  var commands=ReplayActions.Get(state,route);Check(commands.Count==1&&commands[0].Enabled&&commands[0].Label.StartsWith("Refaire"),"Both UI menus receive a start command for a completed route");
  state.CategoryStates=new CategoryStates(null);int opened=0;PathingCategory openedCategory=null;state.CategoryStates.TriggerOpenCategoryView+=(_,e)=>{opened++;openedCategory=e.Category;Check(ReplayMode.Active(state,e.Category),"Replay active before explorer opens");};
  int revision=ReplayMode.For(state).Revision;commands[0].Execute();Check(opened==1&&Object.ReferenceEquals(openedCategory,route),"Start opens exact selected family in explorer");Check(ReplayMode.Active(state,route)&&ReplayMode.For(state).Revision>revision,"UI command starts replay and invalidates popup menus");
  commands=ReplayActions.Get(state,route);Check(commands.Count==2&&commands[0].Label.StartsWith("Recommencer")&&commands[1].Label.Contains("suivi normal"),"Reopen menus expose restart and restore commands");
  commands[1].Execute();Check(opened==1,"Stop does not reopen explorer");Check(!ReplayMode.Active(state,route)&&CompletionUtil.IsCompleted(route,state),"UI stop command restores completed route without changing API data");
  Check(ReplayActions.Get(state,index.Root).Count==0,"Global root cannot reset every pack by accident");
  var missing=CategoryIndex.Empty.Root.GetOrAdd("unowned");var unavailable=ReplayActions.Get(state,missing);Check(unavailable.Count==1&&!unavailable[0].Enabled,"Unowned folders explain the need to select a child instead of hiding the action");
  Check(ReplayActions.TryStartFromCheck(state,one,true),"Clicking a blocked completed success starts only its selected branch");
  Check(ReplayMode.Active(state,one)&&!ReplayMode.Active(state,two),"Direct checkbox replay does not reactivate sibling success");
  ReplayMode.Consume(state,marker);Check(!ReplayActions.TryStartFromCheck(state,one,true)&&ReplayMode.Hidden(state,marker),"Checking an active replay never resets its temporary progress");
  ReplayMode.For(state).Stop(pa,one.Namespace);Check(!ReplayActions.TryStartFromCheck(state,two,false)&&!ReplayMode.Active(state,two),"Ordinary checkboxes keep their normal behavior");
  Check(!ReplayActions.TryStartFromCheck(state,index.Root,true),"Global checkbox cannot start replay of all packs");
  Check(state.AchievementStates.GetCompletedStatus(156)==true,"Checkbox replay preserves completed API achievement");
  ReplayActions.Get(state,two)[0].Execute();Check(opened==2&&Object.ReferenceEquals(openedCategory,two),"Start opens exact selected success instead of family");ReplayMode.For(state).Stop(pa,two.Namespace);
  var fresh=State(index.Root);Check(!ReplayMode.Active(fresh,one),"New module state starts in normal mode");
  foreach(string file in Directory.GetFiles(packs,"*-FR-Classement-des-succes.taco")){
   var options=new PackLoadOptions{UseBinaryIndex=false};options.VendorPrefixes.Add("bh-");var pack=TmfLib.Pack.FromArchive(file,options);pack.LoadIndex();var tree=CategoryIndex.Build(new[]{(pack,pack.Categories)});var nodes=tree.All().Where(c=>!c.Root&&c.Pack!=null&&!String.IsNullOrEmpty(c.Namespace)).ToList();Check(nodes.Count>100,"Native category identities available for "+Path.GetFileName(file));var selected=nodes.OrderByDescending(c=>c.Namespace.Length).First();var ps=State(tree.Root);ReplayMode.For(ps).Start(selected.Pack,selected.Namespace);Check(ReplayMode.Active(ps,selected),"Pack selected branch recognized "+Path.GetFileName(file));var outsideNode=nodes.FirstOrDefault(c=>!ReplayLedger.Within(c.Namespace,selected.Namespace));if(outsideNode!=null)Check(!ReplayMode.Active(ps,outsideNode),"Pack other category unaffected "+Path.GetFileName(file));ReplayMode.For(ps).Stop(selected.Pack,selected.Namespace);Check(!ReplayMode.Active(ps,selected),"Pack branch returns to normal "+Path.GetFileName(file));Console.WriteLine("Native pack replay scope: "+Path.GetFileName(file));
  }
  for(int n=0;n<1000;n++){var p="test.branch"+n;ledger.Start(a,p);ledger.Consume(a,p,"x");Check(!ledger.Active(a,p+"extra")&&ledger.Hidden(a,p,"x")&&!ledger.Hidden(b,p,"x"),"Generated scope isolation "+n);}
 }
}
}
