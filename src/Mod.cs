using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Collections.Generic;
using System.Text.Json;
using HarmonyLib;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Combat;
using Meitou.Game.Ui;
using Meitou.Game.Host.Input;
using Meitou.Data.Ui;
using System.Numerics;
namespace CombatStyles;
public sealed class Mod:IMod,IUiExtension {
 public string Id=>"CombatStyles.window";
 public class Settings {
   public Dictionary<string,Dictionary<string,float>> Ranges{get;set;}=new();
   public Dictionary<string,string[]> Members{get;set;}=new();
   public Dictionary<string,string[]> Presets{get;set;}=new();
   public float X{get;set;}=-1;public float Y{get;set;}=-1;
 }
 public Settings data=new();
 string path;
 static volatile Dictionary<string,HashSet<string>> filters=new();
 static string Identity(LastingId id,string record)=>id.Value+"@"+record;
 const string Global="@all";
 record Trial(string Fighter,string Move,float Distance,bool Original);
 static volatile Trial trial;
 static volatile Dictionary<string,Dictionary<string,float>> ranges=new();
 public void Publish(){
   ranges=data.Ranges.ToDictionary(x=>x.Key,x=>new Dictionary<string,float>(x.Value));
   filters=data.Members.Where(x=>x.Value.Length>0).ToDictionary(x=>x.Key,x=>new HashSet<string>(x.Value));
 }
 bool saved;
 public void Save(){
  saved=false;
  Publish();
  try{File.WriteAllText(path+".tmp",JsonSerializer.Serialize(data,new JsonSerializerOptions{WriteIndented=true}));File.Move(path+".tmp",path,true);saved=true;}
  catch(Exception){message="Settings active in memory. Could not write styles.json.";}
 }
 public void Setup(GameDatabase db,string folder){
  trial=null;database=db;path=Path.Combine(folder,"styles.json");
  if(File.Exists(path))data=JsonSerializer.Deserialize<Settings>(File.ReadAllText(path))??new();
  Publish();preset=data.Presets.Keys.OrderBy(k=>k).FirstOrDefault()??"";
  entries=db.Records.Values.Where(r=>r.Type.ToString()=="CombatTechnique").Select(r=>new Entry(r,CombatTechnique.From(r)))
    .Where(e=>!e.T.Disabled&&!e.T.IsBlock&&!e.T.IsDodge&&((int)e.T.Kinds&255)!=0)
    .OrderBy(e=>e.R.Name,StringComparer.OrdinalIgnoreCase).ThenBy(e=>e.R.StringId).ToArray();
  mods=new[]{"All sources","Base game"}.Concat(entries.SelectMany(e=>e.R.ModifiedBy.Prepend(e.R.DefinedBy)).Distinct().OrderBy(s=>s)).ToArray();
 }
 public void Initialize(ModContext c){
  Setup(c.Data,c.Folder);
  Hook();
  c.AddUi(this);c.AddFrame(Frame);
  c.AddKeyAction("styles","Meitou Combat Editor",_=>Toggle(),new[]{Binding.Of(Key.F7).With(KeyModifiers.Alt)});
  c.Log("Meitou Combat Editor ready, "+entries.Length+" attack records. Alt+F7");
 }
 static volatile bool punchFix;
 bool displayedFix;
 static void SyncFix(CombatSystem __instance)=>punchFix=__instance.PunchReachFix;

 // Mirror CombatSystem.PunchReachFix. Mixed techniques use the unarmed flag too.
 internal static float Effective(CombatTechnique t,float d,bool fix){
   return fix && !t.IsBlock && !t.IsDodge && (t.Kinds & WeaponKinds.Unarmed)!=0
      && d<0 && d> -100 ? -d : d;
 }
 float DefaultRange=>Effective(watching.T,watching.T.AttackDistance,punchFix);
 void RefreshRange(){
   if(watching!=null && displayedFix!=punchFix)CancelTrial();
 }
 public static void Hook(){
  var h=new Harmony("meitou.combatstyles.attack");
  var setter=AccessTools.PropertySetter(typeof(CombatSystem),nameof(CombatSystem.PunchReachFix));
  if(Harmony.GetPatchInfo(setter)?.Owners.Contains(h.Id)!=true)h.Patch(setter,postfix:new HarmonyMethod(typeof(Mod),nameof(SyncFix)));
  var method=AccessTools.Method(typeof(CombatSystem),"StartAttack");
  if(method.GetParameters()[3].ParameterType!=typeof(CharacterCold))throw new InvalidOperationException("Attack signature changed");
  if(Harmony.GetPatchInfo(method)?.Owners.Contains(h.Id)!=true)h.Patch(method,transpiler:new HarmonyMethod(typeof(Mod),nameof(Rewrite)));
 }
 static IEnumerable<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> il){
  int count=0;
  var chooser=AccessTools.Method(typeof(TechniqueChooser),"ChooseAttack");
  foreach(var op in il){
   if(op.Calls(chooser)){
     count++;yield return new CodeInstruction(OpCodes.Ldarg_S,(byte)4).MoveLabelsFrom(op);
     yield return new CodeInstruction(OpCodes.Ldarg_0);
     yield return CodeInstruction.Call(typeof(Mod),nameof(PickLive));
   }else yield return op;
  }
  if(count!=1)throw new InvalidOperationException("Unexpected attack selection count");
 }
 static int PickLive(IReadOnlyList<CombatTechnique> all,in AttackQuery q,float roll,out float reach,CharacterCold actor,CombatSystem system){
   punchFix=system.PunchReachFix;
   return Pick(all,in q,roll,out reach,actor);
 }
 public static int Pick(IReadOnlyList<CombatTechnique> all,in AttackQuery q,float roll,out float reach,CharacterCold actor){
  bool fix=punchFix;var map=filters;var edits=ranges;var live=trial;
  if(edits.ContainsKey(Global)||(actor!=null&&actor.IsPlayer&&!actor.LastingId.IsNone)){
   var key=actor!=null&&actor.IsPlayer&&!actor.LastingId.IsNone?Identity(actor.LastingId,actor.RecordId):"";
   edits.TryGetValue(Global,out var shared);
   map.TryGetValue(key,out var off);edits.TryGetValue(key,out var local);
   if(live?.Fighter!=key)live=null;
   if(off!=null||local!=null||live!=null||shared!=null){
    CombatTechnique[] copy=null;
    for(int i=0;i<all.Count;i++){
      var t=all[i];if(t.Disabled||t.IsBlock||t.IsDodge)continue;
      string id=t.StringId;
      if(off?.Contains(id)==true){copy??=all.ToArray();copy[i]=t with {Disabled=true};continue;}
      float d;
      if(live?.Move==id){if(live.Original)continue;d=live.Distance;}
      else if((shared==null||!shared.TryGetValue(id,out d))&&(local==null||!local.TryGetValue(id,out d)))continue;
      if(!float.IsFinite(d)||d< -100||d>100||t.AttackDistance< -100)continue;
      d=Effective(t,d,fix);
      copy??=all.ToArray();
      copy[i]=t with {AttackDistance=d,AttackDistanceMinVsStatic=Math.Min(t.AttackDistanceMinVsStatic,Math.Max(0,d))};
    }
    if(copy!=null)return TechniqueChooser.ChooseAttack(copy,in q,roll,out reach);
   }
  }  return TechniqueChooser.ChooseAttack(all,in q,roll,out reach);
 }
 public record Entry(GameRecord R,CombatTechnique T);
 public record Member(string Key,string Name);
 public Entry[] entries=Array.Empty<Entry>();
 public Member[] team=Array.Empty<Member>();
 string[] mods;
 string selected="",preset="",draft="",message="Changes save automatically. Blocked attacks stay off.";
 bool open; int category,source,page;
 string[] cats={"All","Martial Arts","Katanas","Sabres","Heavy","Polearms","Hackers","Blunt"};
 WeaponKinds[] kinds={0,WeaponKinds.Unarmed,WeaponKinds.Katana,WeaponKinds.Sabre,WeaponKinds.Heavy,WeaponKinds.Polearm,WeaponKinds.Hacker,WeaponKinds.Blunt};
 public void Toggle(){Leave();open=!open;page=0;if(open){selected="";team=Array.Empty<Member>();}}
 void Frame(ModFrame f){
  if(!open)return;
  RefreshRange();
  if(f.TitleOpen){Leave();open=false;return;}
  var players=f.Snapshot?.Characters;
  var a=players?.FirstOrDefault(x=>x.IsPlayer&&x.FirstSelected&&f.Selected.Contains(x.Id))
       ??players?.FirstOrDefault(x=>x.IsPlayer&&f.Selected.Contains(x.Id));
  if(a==null||a.LastingId.IsNone){Leave();selected="";look=null;team=Array.Empty<Member>();return;}
  Follow(new Member(Identity(a.LastingId,a.RecordId),a.Name),a.Appearance);
 }
 Meitou.Data.Characters.CharacterAppearance look;
 void Follow(Member who,Meitou.Data.Characters.CharacterAppearance appearance){
   bool changed=selected!=who.Key;
   if(changed||team.Length==0||team[0].Name!=who.Name)team=new[]{who};
   if(changed){selected=who.Key;message="";draft="";}
   if(changed||look!=appearance){
     bool was=female;look=appearance;female=look?.Female??false;
     if(watching!=null){
       if(changed||was!=female)Watch(watching);
       else Preview.Current?.Dress(look);
     }
   }
 }
 GameDatabase database;
 Preview[] banks=new Preview[2];
 Entry watching;
 bool female;
 string stage;
 bool dummy,editing;
 float distance;
 string notice="";
 void CancelTrial(){
   trial=null;editing=false;notice="";displayedFix=punchFix;
   if(watching!=null){
     distance=DefaultRange;
     if(data.Ranges.TryGetValue(Global,out var shared)&&shared.TryGetValue(watching.R.StringId,out var globalDistance))distance=Effective(watching.T,globalDistance,punchFix);
     else if(data.Ranges.TryGetValue(selected,out var map)&&map.TryGetValue(watching.R.StringId,out float d))distance=Effective(watching.T,d,punchFix);
   }
   UpdateTarget();
 }
 void UpdateTarget(){
   if(Preview.Current is Preview p){p.Dummy=dummy;p.Distance=Math.Clamp(distance,-100,100);}
 }
 void RangeControl(string cmd){
   RefreshRange();
   if(cmd=="dummy"){dummy=!dummy;UpdateTarget();return;}
   if(watching.T.AttackDistance< -100)return;
   if(cmd=="edit"){editing=true;dummy=true;notice="";UpdateTarget();return;}
   if(!editing)return;
   if(cmd=="cancel"){CancelTrial();return;}
   string id=watching.R.StringId;
   if(cmd=="commit"){
     var old=data.Ranges;
     data.Ranges=old.ToDictionary(x=>x.Key,x=>new Dictionary<string,float>(x.Value));
     foreach(var map in data.Ranges.Values)map.Remove(id);
     if(distance!=DefaultRange){
       if(!data.Ranges.TryGetValue(Global,out var changes))data.Ranges[Global]=changes=new();
       changes[id]=distance;
     }
     data.Ranges=data.Ranges.Where(x=>x.Value.Count>0).ToDictionary(x=>x.Key,x=>x.Value);
     Save();
     if(!saved){
       data.Ranges=old;
       Publish();notice="Save failed. Check folder permissions.";return;
     }     CancelTrial();notice="Saved for all fighters and NPCs";return;
   }
   if(cmd=="default")distance=DefaultRange;
   else if(cmd=="minus"||cmd=="plus")distance=Math.Clamp(distance+(cmd=="plus"?.5f:-.5f),punchFix&&watching.T.Kinds.HasFlag(WeaponKinds.Unarmed)?0:-100,100);
   else return;
   notice="";trial=new Trial(selected,id,distance,distance==DefaultRange);UpdateTarget();
 }
 void Watch(Entry entry){
    watching=entry;CancelTrial();
    try{
       var bank=banks[female?1:0]??=new Preview(database,female);
       Preview.Current=bank.Start(entry,kinds[category])?bank:null;
       Preview.Current?.Dress(look);
    }catch(Exception){Preview.Current=null;}UpdateTarget();
 }
 void Leave(){trial=null;editing=false;ModPointer.Clear();watching=null;Preview.Current=null;}
 void Controls(string a){
    if(a is "edit" or "dummy" or "cancel" or "commit" or "plus" or "minus" or "default"){RangeControl(a);return;}
    if(a=="back"){Leave();return;}
    if(a=="prev"||a=="next"){
       var options=List();int index=Step(Array.FindIndex(options,x=>x.R.StringId==watching.R.StringId),options.Length,a=="next");
       page=index/Rows;Watch(options[index]);return;
    }
    var p=Preview.Current;if(p==null)return;
    switch(a){
      case "pause":p.paused=!p.paused;break;
      case "restart":p.Restart();break;
      case "speed":p.rate=p.rate==1?.5f:p.rate==.5f?.25f:1;break;
      case "earlier":p.Step(-.025f);break;
      case "later":p.Step(.025f);break;
    }
 }

 string act,drag,edit,plain,muted,bar,heading,button,active,field,band;
 UiRegistration reg;
 public void Register(UiRegistration r){
  reg=r;
  act=r.RegisterAction("choose",e=>Click(e.Argument));edit=r.RegisterAction("name",e=>draft=e.Text);

  drag=r.RegisterAction("move",e=>{
    if(e.Kind==UiEventKind.Drag){data.X=Math.Max(0,data.X+e.Delta.X);data.Y=Math.Max(0,data.Y+e.Delta.Y);}
    if(e.Kind==UiEventKind.Release)Save();
  });
  string Style(string key,Vector4 bg,Vector4 ink,string skin="",float size=.95f)=>r.RegisterStyle(key,new UiStyle{Background=bg,Text=ink,Skin=skin,TextScale=size,TextAlign="Left VCenter",TextPadding=new UiInsets(4,0,4,0)});
  var ivory=new Vector4(.91f,.86f,.75f,1);var dark=new Vector4(.13f,.1f,.08f,1);var zero=Vector4.Zero;
  stage=Style("stage",dark,ivory,"CombatStylesStage");button=Style("button",dark,ivory,"CombatStylesButton");active=Style("active",ivory,dark,"CombatStylesSelected");
  plain=Style("text",zero,ivory);muted=Style("hint",zero,new Vector4(.77f,.67f,.52f,1),"",.86f);
  bar=Style("bar",ivory,dark,"CombatStylesHeader");heading=Style("title",zero,dark,"",1.06f);
  field=Style("field",new Vector4(.20f,.17f,.14f,1),ivory);band=Style("stripe",new Vector4(.14f,.125f,.11f,1),ivory);
  r.AddKeyInput(k=>{if(open&&k.Cancel&&k.Kind==UiKeyInputKind.Down){if(watching!=null)Leave();else open=false;return true;}return false;});
  r.Contribute(UiSlots.Overlay,Build,order:68);
 }
 const int Rows=8;
 string[] Blocked()=>data.Members.TryGetValue(selected,out var x)?x:Array.Empty<string>();
 Entry[] List()=>entries.Where(e=>(category==0||(e.T.Kinds&kinds[category])!=0)&&(source==0||(source==1&&(e.R.DefinedBy=="gamedata.base"||e.R.DefinedBy=="rebirth.mod"||e.R.DefinedBy=="Newwworld.mod"||e.R.DefinedBy=="Dialogue.mod"))||e.R.DefinedBy==mods[source]||e.R.ModifiedBy.Contains(mods[source]))).ToArray();
 static int Step(int i,int n,bool next)=>(i+n+(next?1:-1))%n;
 public void Click(string a){
   if(a=="close"){Leave();open=false;return;}
   if(a.StartsWith("view:")){var e=entries.FirstOrDefault(x=>x.R.StringId==a.Substring(5));if(e!=null)Watch(e);return;}
   if(watching!=null&&!a.StartsWith("toggle:")){Controls(a);return;}
   if(team.Length==0)return;
   if(a.StartsWith("cat")){category=int.Parse(a.Substring(3));page=0;return;}
   if(a.StartsWith("source")){source=Step(source,mods.Length,a.EndsWith("+"));page=0;return;}
   if(a.StartsWith("page")){page+=a.EndsWith("+")?1:-1;return;}
   if(a.StartsWith("preset")){
     var names=data.Presets.Keys.OrderBy(s=>s).ToArray();
     if(names.Length>0)preset=names[Step(Array.IndexOf(names,preset),names.Length,a.EndsWith("+"))];return;
   }
   if(!team.Any(m=>m.Key==selected))return;
   var off=new HashSet<string>(Blocked());
   if(a.StartsWith("toggle:")){var id=a.Substring(7);if(!off.Add(id))off.Remove(id);message="Updated this fighter. No fallback if all eligible attacks are off.";}
   else if(a=="reset"){off.Clear();data.Ranges.Remove(selected);message="Fighter reset. Global ranges unchanged.";}
   else if(a=="allow"||a=="exclude"){
      foreach(var e in List())if(a=="allow")off.Remove(e.R.StringId);else off.Add(e.R.StringId);
      message="Updated all pages of this filter. No fallback if all eligible attacks are off.";
   }else if(a=="save"){
     var n=draft.Trim();if(n.Length==0){message="Enter a preset name first.";return;}
     if(data.Presets.ContainsKey(n)){message="That preset already exists. Choose another name.";return;}
     data.Presets[n]=off.ToArray();preset=n;draft="";message="Preset saved. Choose another fighter and press Apply.";
   }else if(a=="apply"&&data.Presets.TryGetValue(preset,out var p)){off=new(p);message="Applied "+preset+" to this fighter.";}
   else return;
   data.Members[selected]=off.ToArray();Save();
 }
 public UiNode Build(UiFrameContext f){
   var root=new UiNode("cs-root"){Placement=UiPlacement.Fill,Layer=UiOverlayLayer.Popup,Pickable=false};
   if(!open)return root;
   float w=Math.Clamp(f.Viewport.Width-12,700,880),h=596;
   data.X=Math.Clamp(data.X<0?(f.Viewport.Width-w)/2:data.X,0,Math.Max(0,f.Viewport.Width-w));
   data.Y=Math.Clamp(data.Y<0?(f.Viewport.Height-h)/2:data.Y,0,Math.Max(0,f.Viewport.Height-h));
   var win=new UiNode("cs-window"){Placement=new UiPlacement(w,h,data.X,data.Y,null,null)};
   root.Children.Add(win);Layout.Decorate(win,reg);
   int count=0;
   void Add(string text,string style,float x,float y,float width,float height=26,string arg="",UiNodeKind kind=UiNodeKind.Label){
    bool move=arg=="drag",input=kind==UiNodeKind.TextBox;
    win.Children.Add(new UiNode("cs-"+(++count),kind){Animated=style==stage,Text=text,Style=style,Placement=new UiPlacement(width,height,x,y,null,null),
     Action=move?drag:input?edit:arg==""?"":act,Argument=arg,Pickable=input||arg!="",MaxLength=26,
     Pointer=move?UiPointerEvents.Drag|UiPointerEvents.Release:UiPointerEvents.None});
   }
   void Btn(string caption,string a,float x,float y,float width,bool hot=false)=>Add(caption,hot?active:button,x,y,width,26,a,UiNodeKind.Button);
   string Short(string s,float width){int n=Math.Max(4,(int)(width/8));return s.Length>n?s.Substring(0,n-1)+"…":s;}
   Add("",bar,16,15,w-32,34,"",UiNodeKind.Panel);Add("MEITOU COMBAT EDITOR    /    Alt + F7",heading,22,16,w-76,32,"drag");Btn("X","close",w-48,19,26);
   if(team.Length==0){Add("Select a player character in a loaded game.",plain,22,66,w-44);return root;}
   int member=Array.FindIndex(team,m=>m.Key==selected);if(member<0){member=0;selected=team[0].Key;}
      if(watching!=null){
     RefreshRange();
     var p=Preview.Current;
     var r=watching.R;
     Btn("< Back","back",18,58,90);
     Add(Short(r.Name+"   /   "+watching.T.AnimName,w-364),plain,116,58,w-364);
     bool enabled=!Blocked().Contains(r.StringId);
     Btn(enabled?"[X] Allowed":"[ ] Blocked","toggle:"+r.StringId,w-142,58,124,enabled);
     Add("",band,18,92,w-36,354,"",UiNodeKind.Panel);
     if(p!=null)Add("",stage,18,92,w-36,354,"",UiNodeKind.Panel);
     else Add("Clip unavailable for this rig. Choose a different move.",plain,40,225,w-80);
     Add(Short(team[member].Name+"   /   "+(p?.Weapon??"")+"   /   "+r.DefinedBy,w-260),muted,19,449,w-260);
     Btn("< Prev","prev",w-228,450,101);Btn("Next >","next",w-121,450,103);
     if(p!=null){
       float cw=(w-30)/5;
       string[] labels={p.paused?"Play":"Pause","Replay",p.rate.ToString("0.##")+"x","- Step","+ Step"};
       string[] ops={"pause","restart","speed","earlier","later"};
       for(int i=0;i<ops.Length;i++)Btn(labels[i],ops[i],18+cw*i,488,cw-6);
     }
     bool adjustable=watching.T.AttackDistance>= -100;
     Btn(dummy?"Opponent ON":"Opponent OFF","dummy",18,523,138,dummy);
     string value=adjustable?distance.ToString("0.##"):"Special";
     if(editing){
       Btn("-","minus",162,523,36);Add("Range "+value,plain,206,523,96);
       Btn("+","plus",302,523,36);
       Btn("Reset","default",346,523,80);Btn("Cancel","cancel",432,523,86);
       Btn("Save for All","commit",524,523,w-542,true);
     }else{
       Add("Range "+value,plain,166,523,106);
       if(adjustable)Btn("Edit Range","edit",274,523,119);
       Add(Short(p?.ModelStatus??"",w-425),muted,407,523,w-425);
     }
     string tip=editing?"Original "+DefaultRange.ToString("0.##")+"   /   Trial on this fighter. Save applies to all players and NPCs.":(data.Ranges.TryGetValue(Global,out var gm)&&gm.ContainsKey(r.StringId)?"Global range":"Middle drag to rotate")+"   /   Opponent spacing is approximate.";
     Add(Short(notice.Length>0?notice:tip,w-36),muted,18,552,w-36);
     return root;
   }

   float mid=w/2;
   Add(Short(team[member].Name,mid-26),plain,21,58,mid-26);
   Btn("<","source-",mid+6,58,30);Btn(">","source+",w-48,58,30);
   Add(Short("Source   /   "+mods[source],mid-94),plain,mid+40,58,mid-94);
   float step=(w-32)/8;
   for(int i=0;i<8;i++)Btn(cats[i],"cat"+i,18+i*step,92,step-4,i==category);
   var list=List();int pages=Math.Max(1,(list.Length+Rows-1)/Rows);page=Math.Clamp(page,0,pages-1);
   float col=w*.43f;
   Add("ATTACK   /   CLIP",muted,18,121,col-20);Add("SOURCE   /   LAST EDIT",muted,col,121,w-col-96);
   var blocked=Blocked();
   int row=0;
   foreach(var e in list.Skip(page*Rows).Take(Rows)){
    float y=148+row*35;
    if(row++%2==0)Add("",band,18,y,w-36,34,"",UiNodeKind.Panel);
    Add(Short(e.R.Name,col-24),plain,20,y,col-24,17);Add(Short(e.T.AnimName??"",col-24),muted,20,y+16,col-24,17);
    float sw=w-col-198;Btn("Preview","view:"+e.R.StringId,w-190,y+4,84);
    Add(Short(e.R.DefinedBy,sw),plain,col,y,sw,17);Add(Short(e.R.ModifiedBy.LastOrDefault()??"Original",sw),muted,col,y+16,sw,17);
    bool on=!blocked.Contains(e.R.StringId);Btn(on?"[X] ON":"[ ] OFF","toggle:"+e.R.StringId,w-100,y+4,78,on);
   }
   Btn("<","page-",18,435,32);Add((page+1)+" / "+pages+"    ·    "+list.Length+" moves",plain,55,435,174);Btn(">","page+",231,435,32);
   Btn("Allow filtered","allow",w-420,435,132);Btn("Block filtered","exclude",w-282,435,132);Btn("Reset fighter","reset",w-144,435,126);
   Add("NEW PRESET NAME",muted,18,468,192);Add("SAVED STYLES",muted,mid,468,190);
   Add(draft,field,18,493,mid-125,26,"",UiNodeKind.TextBox);Btn("Save","save",mid-101,493,88);
   Btn("<","preset-",mid,493,30);Btn(">","preset+",w-144,493,30);
   Add(Short(preset==""?"No presets":preset,mid-184),plain,mid+34,493,mid-184);Btn("Apply","apply",w-108,493,90);
   Add(Short(entries.All(x=>blocked.Contains(x.R.StringId))?"ALL MELEE ATTACKS BLOCKED    /    Reset fighter to restore attacks.":message,w-36),muted,18,527,w-36);
   Add("ON allows a move when eligible. Filters affect all pages. Presets include all weapon categories.",muted,18,551,w-36);
   return root;
 }
}








