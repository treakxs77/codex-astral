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
public BehaviorStates BehaviorStates => default;
public AchievementStates AchievementStates { get; set; }
public RaidStates RaidStates => default;
public CategoryStates CategoryStates => default;
public MapStates MapStates => default;
public UserResourceStates UserResourceStates => default;
public UiStates UiStates => default;
public CachedMumbleStates CachedMumbleStates => default;
public KvStates KvStates => default;
public SafeList<IPathingEntity> Entities => default;
}
class IntegrationTests {
 static string dir;static int checks;static string snapshot;
 static void Assert(string name,bool test){if(!test)throw new Exception("FAIL "+name);checks++;}
 static Assembly Resolve(object sender,ResolveEventArgs e){var n=new AssemblyName(e.Name).Name;var p=n=="Pathing"?Path.Combine(dir,"Pathing.dll"):Directory.GetFiles(Path.Combine(dir,"references")).FirstOrDefault(f=>Path.GetFileNameWithoutExtension(f).Equals(n,StringComparison.OrdinalIgnoreCase));return p==null?null:Assembly.LoadFrom(p);}
 static int Main(string[] args){dir=Path.GetFullPath(args[0]);argsPacks=Path.GetFullPath(args[1]);if(args.Length>1)snapshot=Console.In.ReadToEnd();AppDomain.CurrentDomain.AssemblyResolve+=Resolve;try{return Run();}catch(Exception e){Console.Error.WriteLine(e);return 1;}}
 static void Set(object instance,string field,object value){instance.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(instance,value);}
 static StubState State(){
  var s=new StubState{RootCategory=CategoryIndex.Empty.Root,AchievementStates=new AchievementStates(null)};
  s.UserConfiguration=(ModuleSettings)FormatterServices.GetUninitializedObject(typeof(ModuleSettings));
  Set(s.UserConfiguration,"<PackOrganizeCompletedAchievements>k__BackingField",(SettingEntry<bool>)Activator.CreateInstance(typeof(SettingEntry<bool>), BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic, null, new object[]{true}, null));
  Set(s.AchievementStates,"_completionDataAvailable",true);
  return s;
 }
 static void Done(StubState state,int id,bool done=true,int? repeats=null){
  var dict=(ConcurrentDictionary<int,AchievementStatus>)typeof(AchievementStates).GetField("_achievementStates",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(state.AchievementStates);
  dict[id]=new AchievementStatus(new AccountAchievement{Id=id,Done=done,Repeated=repeats});
 }

 static PathingCategory ReadPack(string file) {
  var options=new PackLoadOptions{UseBinaryIndex=false};options.VendorPrefixes.Add("bh-");
  var pack=TmfLib.Pack.FromArchive(file,options);pack.LoadIndex();
  if(pack.Error!=null)throw pack.Error;
  return CategoryIndex.Build(new[]{(pack,pack.Categories)}).Root;
 }
 static PathingCategory Fixture(string xml) {
  var file=Path.Combine(dir,"fixture-v2.taco");
  using(var zip=ZipFile.Open(file,ZipArchiveMode.Create))using(var w=new StreamWriter(zip.CreateEntry("categories.xml").Open()))w.Write("<OverlayData><MarkerCategory name=\"test\" completion-track=\"true\">"+xml+"</MarkerCategory></OverlayData>");
  try{return ReadPack(file);}finally{System.IO.File.Delete(file);}
 }
 static int Run(){
  Assert("metadata embedded",CompletionUtil.Known.Count>8000);
  var state=State();state.RootCategory=Fixture(
   "<MarkerCategory name=\"one\" achievementid=\"156\"/>"+
   "<MarkerCategory name=\"two\" achievementid=\"155\"/>"+
   "<MarkerCategory name=\"lantern\" achievementid=\"6239\"/>"+
   "<MarkerCategory name=\"unknown\" achievementid=\"999999\"/>"+
   "<MarkerCategory name=\"bit\" achievementid=\"156\" achievementbit=\"0\"/>"+
   "<MarkerCategory name=\"group\" completion-achievements=\"155,156\"/>"+
   "<MarkerCategory name=\"invalid\" completion-achievements=\"156,invalid\"/>"+
   "<MarkerCategory name=\"parentbit\" achievementid=\"156\"><MarkerCategory name=\"lantern\" achievementid=\"6239\" achievementbit=\"0\"/></MarkerCategory>"+
   "<MarkerCategory name=\"parent\" achievementid=\"156\"><MarkerCategory name=\"repeat\" achievementid=\"6239\"/></MarkerCategory>"+
   "<MarkerCategory name=\"farm\" completion-keepavailable=\"true\"><MarkerCategory name=\"route\" achievementid=\"156\"/></MarkerCategory>");
  var root=state.RootCategory;var a=root.Find("test.one");Done(state,156);
  Assert("real v2 reader and attributes",CompletionUtil.IsCompleted(a,state));
  Set(state.AchievementStates,"_completionDataAvailable",false);Assert("API unavailable",!CompletionUtil.IsCompleted(a,state));Set(state.AchievementStates,"_completionDataAvailable",true);
  Done(state,155,false);Assert("in progress",!CompletionUtil.IsCompleted(root.Find("test.two"),state));
  Done(state,6239);Assert("lantern remains available",!CompletionUtil.IsCompleted(root.Find("test.lantern"),state));
  Done(state,999999);Assert("unknown ID stays available",!CompletionUtil.IsCompleted(root.Find("test.unknown"),state));
  Assert("bit not whole achievement",!CompletionUtil.IsCompleted(root.Find("test.bit"),state));
  Assert("partial group",!CompletionUtil.IsCompleted(root.Find("test.group"),state));Done(state,155);
  Assert("finished group",CompletionUtil.IsCompleted(root.Find("test.group"),state));
  Assert("invalid ID",!CompletionUtil.IsCompleted(root.Find("test.invalid"),state));
  Assert("repeatable descendant bit",!CompletionUtil.IsCompleted(root.Find("test.parentbit"),state));
  Assert("repeatable descendant",!CompletionUtil.IsCompleted(root.Find("test.parent"),state));
  Assert("farming",!CompletionUtil.IsCompleted(root.Find("test.farm.route"),state));
  Set(state.UserConfiguration,"<PackOrganizeCompletedAchievements>k__BackingField",Activator.CreateInstance(typeof(SettingEntry<bool>),BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{false},null));
  Assert("setting disabled",!CompletionUtil.IsCompleted(a,state));
  Set(state.UserConfiguration,"<PackOrganizeCompletedAchievements>k__BackingField",Activator.CreateInstance(typeof(SettingEntry<bool>),BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{true},null));
  Done(state,156,true,1);Assert("repeated account field",!CompletionUtil.IsCompleted(a,state));Done(state,156);
  foreach(var file in Directory.GetFiles(argsPacks,"*-FR-Classement-des-succes.taco")) {
   var packState=State();packState.RootCategory=ReadPack(file);
   foreach(var id in CompletionUtil.Known)Done(packState,id);
   var categories=CategoryUtil.FlattenCategories(packState.RootCategory).ToList();
   Assert("native reader categories "+file,categories.Count>(Path.GetFileName(file).StartsWith("Tehs-")?100:5000));
   Assert("tracking attributes "+file,categories.Any(c=>CompletionUtil.Enabled(c)));
   Assert("completed categories "+file,categories.Any(c=>CompletionUtil.IsCompleted(c,packState)));
   int repeatables=0;
   foreach(var cat in categories)if(cat.ExplicitAttributes.TryGetAttribute("achievementid",out var attr)&&int.TryParse(attr.GetValueAsString(),out int id)&&CompletionUtil.Repeatable.Contains(id)) {
    Assert("repeatable "+cat.Namespace,!CompletionUtil.IsCompleted(cat,packState));repeatables++;
   }
   Console.WriteLine(Path.GetFileName(file)+": "+categories.Count+" categories; "+repeatables+" repeatables protected");
   if(Path.GetFileName(file).StartsWith("Tehs-")){
    var exploration=packState.RootCategory.Find("tt.eod.succes_exploration.succes_6077");
    Assert("Teh exploration native",exploration.LoadedFromPack);
    Done(packState,6077,false);Assert("Teh in progress",!CompletionUtil.IsCompleted(exploration,packState));
    Done(packState,6077);Assert("Teh finished",CompletionUtil.IsCompleted(exploration,packState));
    Assert("Teh repeatable lanterns",!CompletionUtil.IsCompleted(packState.RootCategory.Find("tt.eodl.lantern"),packState));
    Assert("Teh exploration routes",!CompletionUtil.IsCompleted(packState.RootCategory.Find("tt.eod"),packState));
   }
  }
  Console.WriteLine("PASS v2 full pack integration: "+checks+" assertions");return 0;
 }
 static string argsPacks;
}
}
