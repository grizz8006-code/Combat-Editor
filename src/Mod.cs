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
public sealed partial class Mod:IMod,IUiExtension {
 public string Id=>"CombatStyles.window";
 public class Settings {
   public Dictionary<string,Dictionary<string,Limits>> Skills{get;set;}=new();
   public Dictionary<string,Dictionary<string,float>> Ranges{get;set;}=new();
   public Dictionary<string,Dictionary<string,float>> Chances{get;set;}=new();
   public Dictionary<string,string[]> Members{get;set;}=new();
   public Dictionary<string,string[]> Presets{get;set;}=new();
   public float X{get;set;}=-1;public float Y{get;set;}=-1;
 }
 public Settings data=new();
 string path;
 static volatile Dictionary<string,HashSet<string>> filters=new();
 static string Identity(LastingId id,string record)=>id.Value+"@"+record;
 const string Global="@all";
 record Trial(string Fighter,string Move,float Distance,bool Original,bool Chance=false,Limits Skill=null);
 static volatile Trial trial;
 static volatile Dictionary<string,Dictionary<string,float>> ranges=new();
 public void Publish(){
   skills=data.Skills.ToDictionary(x=>x.Key,x=>new Dictionary<string,Limits>(x.Value));
   sample=null;chances=data.Chances.ToDictionary(x=>x.Key,x=>new Dictionary<string,float>(x.Value));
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
  Publish();dummy=showOpponent;preset=data.Presets.Keys.OrderBy(k=>k).FirstOrDefault()??"";
  entries=db.Records.Values.Where(r=>r.Type.ToString()=="CombatTechnique").Select(r=>new Entry(r,CombatTechnique.From(r)))
    .Where(e=>!e.T.Disabled&&!e.T.IsBlock&&!e.T.IsDodge&&((int)e.T.Kinds&255)!=0)
    .OrderBy(e=>e.R.Name,StringComparer.OrdinalIgnoreCase).ThenBy(e=>e.R.StringId).ToArray();
  unarmedFloor=-Math.Clamp((db.Records.Values.FirstOrDefault(r=>r.Name=="FISTS"&&r.Ints.ContainsKey("length"))?.GetInt("length",0)??0)*.5f,0,100);
  Catalog();ModPointer.ScrollList=Scroll;
  mods=new[]{"All sources","Base game"}.Concat(entries.Concat(animalEntries).SelectMany(e=>e.R.ModifiedBy.Prepend(e.R.DefinedBy)).Distinct().OrderBy(s=>s)).ToArray();
 }
 public void Initialize(ModContext c){
  Setup(c.Data,c.Folder);
  var options=new Options(this);
  options.Group=c.AddSettings(options);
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
     yield return new CodeInstruction(OpCodes.Ldarg_1);
     yield return CodeInstruction.Call(typeof(Mod),nameof(PickLive));
   }else yield return op;
  }
  if(count!=1)throw new InvalidOperationException("Unexpected attack selection count");
 }
 static int PickLive(IReadOnlyList<CombatTechnique> all,in AttackQuery q,float roll,out float reach,CharacterCold actor,CombatSystem system,World world){
   punchFix=system.PunchReachFix;
   return SelectAttack(all,in q,roll,out reach,actor,world,system);
 }
 public static int Pick(IReadOnlyList<CombatTechnique> all,in AttackQuery q,float roll,out float reach,CharacterCold actor){
  return SelectAttack(all,in q,roll,out reach,actor,null,null);
 }
 static int SelectAttack(IReadOnlyList<CombatTechnique> all,in AttackQuery q,float roll,out float reach,CharacterCold actor,World world,CombatSystem system){
  var map=filters;var edits=ranges;var live=trial;
  string track=observe;
  if(edits.Count>0||map.Count>0||live!=null||skills.Count>0||chances.Count>0||track.Length>0){
   string[] keys=actor==null?Array.Empty<string>():actor.IsPlayer?
     (actor.LastingId.IsNone?Array.Empty<string>():new[]{Identity(actor.LastingId,actor.RecordId)}):Scopes(actor,world,system);
   string scope=keys.FirstOrDefault(k=>track.StartsWith(k+"|",StringComparison.Ordinal));
   string focus=scope==null?null:track.Substring(scope.Length+1);
   if(focus!=null){context=new(scope,keys,all.ToArray(),q);sample=null;focus=null;}
   return Resolve(all,in q,roll,out reach,keys,scope,focus,live);
  }  return TechniqueChooser.ChooseAttack(all,in q,roll,out reach);
 }
 static int Resolve(IReadOnlyList<CombatTechnique> all,in AttackQuery q,float roll,out float reach,string[] keys,string scope,string focus,Trial live){
   var map=filters;var edits=ranges;
   edits.TryGetValue(Global,out var shared);
   if(live!=null&&!keys.Contains(live.Fighter))live=null;
   var limits=skills;
   bool hasSkills=useSkills&&(limits.ContainsKey(Global)||keys.Any(limits.ContainsKey));
   if(hasSkills||live!=null||shared!=null||keys.Any(k=>map.ContainsKey(k)||edits.ContainsKey(k))){    CombatTechnique[] copy=null;
    for(int i=0;i<all.Count;i++){
      var t=all[i];if(t.Disabled||t.IsBlock||t.IsDodge)continue;
      string id=t.StringId;
      bool denied=false;foreach(var k in keys)if(map.TryGetValue(k,out var off)&&off.Contains(id)){denied=true;break;}
      if(denied){copy??=all.ToArray();copy[i]=t with {Disabled=true};continue;}
      if(hasSkills||useSkills&&live?.Skill!=null){
        Limits req=live?.Move==id?live.Skill:null;
        foreach(var key in keys)req??=ReadLimits(limits,key,id);
        req??=ReadLimits(limits,Global,id);
        if(req!=null){
          copy??=all.ToArray();
          copy[i]=t=t with {MinSkill=req.Min,MaxSkill=req.Max};
        }
      }
      if(!useRanges)continue;
      float d;
      if(live?.Chance==false&&live.Skill==null&&live.Move==id&&!live.Original)d=live.Distance;
      else{
       bool found=false;d=0;
       foreach(var k in keys){
         
         if(edits.TryGetValue(k,out var local)&&local.TryGetValue(id,out d)){found=true;break;}
       }
       if(!found&&(shared==null||!shared.TryGetValue(id,out d)))continue;
      }
      if(!float.IsFinite(d)||d< -100||d>100||t.AttackDistance< -100)continue;
      // Saved and trial offsets are explicit. PunchReachFix already corrected the source technique.
      copy??=all.ToArray();
      copy[i]=t with {AttackDistance=d,AttackDistanceMinVsStatic=Math.Min(t.AttackDistanceMinVsStatic,Math.Max(0,d))};
    }
    if(copy!=null)return Weighted(copy,in q,roll,out reach,keys,live,scope,focus);
   }
   return Weighted(all,in q,roll,out reach,keys,live,scope,focus);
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
 public void Toggle(){Personal();open=!open;page=0;if(open){dummy=showOpponent;search="";group=-1;first=0;selected="";team=Array.Empty<Member>();}}
 void Frame(ModFrame f){
  if(!open)return;
  RefreshRange();
  if(f.TitleOpen){Leave();open=false;return;}
  if(target!=null||browsing)return;
  var players=f.Snapshot?.Characters;
  var a=players?.FirstOrDefault(x=>x.IsPlayer&&x.FirstSelected&&f.Selected.Contains(x.Id))
       ??players?.FirstOrDefault(x=>x.IsPlayer&&f.Selected.Contains(x.Id));
  if(a==null||a.LastingId.IsNone){Leave();selected="";look=null;team=Array.Empty<Member>();return;}
  snapshotKey=Identity(a.LastingId,a.RecordId);snapshot=a.AllSkills?.Count>0?a.AllSkills:a.StoredSkills;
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
 float distance,unarmedFloor;
 string notice="";
 void CancelTrial(){
   trial=null;editing=false;notice="";displayedFix=punchFix;
   if(watching!=null){
     sample=null;chanceMode=skillMode=false;bounds=Saved(watching.T);
     string id=watching.R.StringId;
     distance=Lookup(data.Ranges,selected,id,out var d)||Lookup(data.Ranges,Global,id,out d)?d:DefaultRange;
     factor=Factor(data.Chances,new[]{selected},id,null);
     observe=selected+"|"+id;
   }
   UpdateTarget();
 }
 void UpdateTarget(){
   if(Preview.Current is Preview p){p.Dummy=dummy;p.Distance=Math.Clamp(distance,-100,100);}
 }
 void RangeControl(string cmd){
   RefreshRange();
   if(cmd=="dummy"){dummy=!dummy;UpdateTarget();return;}
   if(cmd=="edit"||cmd=="chance"){
     chanceMode=cmd=="chance";
     if(!chanceMode&&watching.T.AttackDistance< -100)return;
     editing=true;if(!chanceMode)dummy=true;notice="";UpdateTarget();return;
   }
   if(!editing)return;
   if(cmd=="cancel"){CancelTrial();return;}
   string id=watching.R.StringId;
   if(cmd is "commit" or "global" or "personal" or "clearGlobal" or "clearPersonal"){
     bool global=cmd is "global" or "clearGlobal"||cmd=="commit"&&target==null;
     string scope=global?Global:selected;
     var table=chanceMode?data.Chances:data.Ranges;
     var old=table.GetValueOrDefault(scope);
     var row=old==null?new Dictionary<string,float>():new Dictionary<string,float>(old);
     if(cmd.StartsWith("clear"))row.Remove(id);
     else row[id]=chanceMode?factor:distance;
     if(row.Count==0)table.Remove(scope);else table[scope]=row;
     Save();
     if(!saved){
       if(old==null)table.Remove(scope);else table[scope]=old;
       Publish();notice="Save failed. Check folder permissions.";return;
     }
     CancelTrial();notice=(cmd.StartsWith("clear")?"Reset ":"Saved ")+(global?"global":target==null?"pawn":"target")+" edit";return;
   }
   float sign=cmd=="plus"?1:-1;
   if(chanceMode)factor=cmd=="default"?1:Math.Clamp(MathF.Round(factor*10+sign)/10,.1f,10);
   else if(cmd=="default")distance=DefaultRange;
   else distance=Math.Clamp(distance+sign*.5f,watching.T.Kinds==WeaponKinds.Unarmed&&!Beast?unarmedFloor:-100,100);
   notice="";sample=null;trial=liveTrials?new Trial(selected,id,chanceMode?factor:distance,false,chanceMode):null;UpdateTarget();
 }
 void Watch(Entry entry){
    watching=entry;CancelTrial();
    try{
       if(Beast){Preview.Current=BeastPreview(entry);UpdateTarget();return;}
       var bank=banks[female?1:0]??=new Preview(database,female);
       Preview.Current=bank.Start(entry,kinds[category])?bank:null;
       Preview.Current?.Dress(look);
    }catch(Exception){Preview.Current=null;}UpdateTarget();
 }
 void Leave(){skillMode=false;context=null;sample=null;observe="";trial=null;editing=false;ModPointer.Clear();watching=null;Preview.Current=null;}
 void Controls(string a){
    if(a=="skill"||skillMode&&(a is "min-" or "min+" or "max-" or "max+" or "uncap" or "step" or "default" or "cancel" or "personal" or "global" or "clearPersonal" or "clearGlobal")){SkillAction(a);return;}
    if(a is "chance" or "personal" or "global" or "clearGlobal" or "clearPersonal" or "edit" or "dummy" or "cancel" or "commit" or "plus" or "minus" or "default"){RangeControl(a);return;}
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

 string lowStyle,okStyle;
 string reportText="",act,drag,edit,plain,muted,bar,heading,button,active,field,band;
 UiRegistration reg;
 public void Register(UiRegistration r){
  reg=r;
  act=r.RegisterAction("choose",e=>Click(e.Argument));searchAction=r.RegisterAction("search",e=>{search=e.Text??"";first=0;});edit=r.RegisterAction("name",e=>draft=e.Text);

  drag=r.RegisterAction("move",e=>{
    if(e.Kind==UiEventKind.Drag){data.X=Math.Max(0,data.X+e.Delta.X);data.Y=Math.Max(0,data.Y+e.Delta.Y);}
    if(e.Kind==UiEventKind.Release)Save();
  });
  string Style(string key,Vector4 bg,Vector4 ink,string skin="",float size=.95f)=>r.RegisterStyle(key,new UiStyle{Background=bg,Text=ink,Skin=skin,TextScale=size,TextAlign="Left VCenter",TextPadding=new UiInsets(4,0,4,0)});
  var ivory=new Vector4(.91f,.86f,.75f,1);var dark=new Vector4(.13f,.1f,.08f,1);var zero=Vector4.Zero;
  stage=Style("stage",dark,ivory,"CombatStylesStage");button=Style("button",dark,ivory,"CombatStylesButton");active=Style("active",ivory,dark,"CombatStylesSelected");
  plain=Style("text",zero,ivory);muted=Style("hint",zero,new Vector4(.77f,.67f,.52f,1),"",.86f);
  lowStyle=Style("low",zero,new Vector4(1,.57f,.40f,1),"",.85f);okStyle=Style("ok",zero,new Vector4(.65f,.85f,.57f,1),"",.85f);
  bar=Style("bar",ivory,dark,"CombatStylesHeader");heading=Style("title",zero,dark,"",1.06f);
  field=Style("field",new Vector4(.20f,.17f,.14f,1),ivory);band=Style("stripe",new Vector4(.14f,.125f,.11f,1),ivory);
  r.AddKeyInput(k=>{if(open&&k.Cancel&&k.Kind==UiKeyInputKind.Down){if(browsing)browsing=false;else if(watching!=null)Leave();else open=false;return true;}return false;});
  r.Contribute(UiSlots.Overlay,Build,order:68);
 }
 const int Rows=8;
 string[] Blocked()=>data.Members.TryGetValue(selected,out var x)?x:Array.Empty<string>();
 Entry[] List()=>(Beast?animalEntries.Where(e=>e.T.Animal==animalCode):entries.AsEnumerable()).Where(e=>(category==0||(e.T.Kinds&kinds[category])!=0)&&(source==0||(source==1&&(e.R.DefinedBy=="gamedata.base"||e.R.DefinedBy=="rebirth.mod"||e.R.DefinedBy=="Newwworld.mod"||e.R.DefinedBy=="Dialogue.mod"))||e.R.DefinedBy==mods[source]||e.R.ModifiedBy.Contains(mods[source]))).ToArray();
 static int Step(int i,int n,bool next)=>(i+n+(next?1:-1))%n;
 public void Click(string a){
   if(a=="report")return;
   if(a=="close"){Leave();open=false;return;}
   if(WorldAction(a))return;
   if(a.StartsWith("view:")){var e=(Beast?animalEntries:entries).FirstOrDefault(x=>x.R.StringId==a.Substring(5));if(e!=null)Watch(e);return;}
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
   else if(a=="reset"){off.Clear();data.Skills.Remove(selected);data.Chances.Remove(selected);data.Ranges.Remove(selected);message=target==null?"Fighter reset. Global ranges unchanged.":"Target reset. Other rules unchanged.";}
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
    win.Children.Add(new UiNode(arg=="search"?"cs-world-search":"cs-"+(++count),kind){Animated=style==stage,Text=text,Style=style,Placement=new UiPlacement(width,height,x,y,null,null),
     Action=move?drag:input?(arg=="search"?searchAction:edit):arg==""?"":act,Argument=arg,Tooltip=arg=="report"?reportText:arg=="world"?"Edit world NPC ranges and attacks by name, class, squad, faction or animal.":arg.StartsWith("choose:")?arg.Substring(7):"",Pickable=input||arg!="",MaxLength=arg=="search"?80:26,
     Pointer=move?UiPointerEvents.Drag|UiPointerEvents.Release:UiPointerEvents.None});
   }
   void Btn(string caption,string a,float x,float y,float width,bool hot=false)=>Add(caption,hot?active:button,x,y,width,26,a,UiNodeKind.Button);
   string Short(string s,float width){int n=Math.Max(4,(int)(width/8));return s.Length>n?s.Substring(0,n-1)+"…":s;}
   Add("",bar,16,15,w-32,34,"",UiNodeKind.Panel);Add("MEITOU COMBAT EDITOR    /    Alt + F7",heading,22,16,w-76,32,"drag");Btn("X","close",w-48,19,26);
   float step=(w-32)/8;
   if(browsing){
     Btn("< Back","return",18,58,96);Add("WORLD NPCs",heading,130,58,165);
     Btn("My squad","player",w-140,58,122);
     Add("Search",plain,18,94,80);Add(search,field,94,94,w-210,26,"search",UiNodeKind.TextBox);
     Btn("Clear","clear",w-104,94,86);
     for(int i=-1;i<labels.Length;i++)Btn(i<0?"All":labels[i],"group:"+i,18,132+(i+1)*33,142,i==group);
     var matches=Results();
     first=Math.Clamp(first,0,Math.Max(0,matches.Length-Visible));
     listBounds=new UiRect(data.X+166,data.Y+129,w-180,364);
     int n=0;
     foreach(var x in matches.Skip(first).Take(Visible)){
       float y=132+30*n++;
       Btn(Short("> "+(group<0?labels[x.Group]+" / ":"")+x.Label,w-392),"choose:"+x.Key,170,y,w-390,x==target);
       Add(Short(x.Record.DefinedBy,192),muted,w-212,y,194,26,"choose:"+x.Key);
     }
     if(n==0)Add("No matches. Try another name or category.",plain,176,156,w-204);
     Btn("<","less",170,496,40);Btn(">","more",w-60,496,40);
     Add((n==0?"0":(first+1)+" - "+(first+n))+" / "+matches.Length+"   Scroll to browse",plain,224,496,w-300);
     Add("Search by name, record ID or source mod. Edits exclude your squad.",muted,18,539,w-36);
     return root;
   }
   if(watching==null){
     observe=selected.Length>0?selected+"|":"";
     Btn("Edit NPCs","world",18+3*step,58,step-4);
     if(target!=null)Btn("My squad","player",18,58,step-4);
   }
   if(team.Length==0){Add("Select a fighter or edit NPCs.",plain,18,58,step*3-4);return root;}
   int member=Array.FindIndex(team,m=>m.Key==selected);if(member<0){member=0;selected=team[0].Key;}
      if(watching!=null){
     RefreshRange();
     var p=Preview.Current;
     var r=watching.R;
     Btn("< Back","back",18,58,90);
     Add(Short(r.Name+"   /   "+watching.T.AnimName,w-364),plain,116,58,w-364);
     bool enabled=!Blocked().Contains(r.StringId);
     Btn(enabled?"[X] Allowed":"[ ] Blocked","toggle:"+r.StringId,w-142,58,124,enabled);
     Add("",band,18,92,w-36,286,"",UiNodeKind.Panel);
     if(p!=null)Add("",stage,18,92,w-36,286,"",UiNodeKind.Panel);
     else Add("Clip unavailable for this rig. Choose a different move.",plain,40,225,w-80);
     Add(Short(team[member].Name+"   /   "+(p?.Weapon??"")+"   /   "+r.DefinedBy,w-260),muted,19,381,w-260);
     Btn("< Prev","prev",w-228,382,101);Btn("Next >","next",w-121,382,103);
     if(p!=null){
       float cw=(w-30)/5;
       string[] labels={p.paused?"Play":"Pause","Replay",p.rate.ToString("0.##")+"x","- Step","+ Step"};
       string[] ops={"pause","restart","speed","earlier","later"};
       for(int i=0;i<ops.Length;i++)Btn(labels[i],ops[i],18+cw*i,420,cw-6);
     }
     bool adjustable=watching.T.AttackDistance>= -100;
     string id=r.StringId,who=target==null?"Pawn":"Target";
     string value=adjustable?distance.ToString("0.##"):"Special";
     string reach=p!=null&&adjustable?p.EffectiveRange.ToString("0.##"):"--";
     string gap=p!=null&&adjustable?p.CenterDistance.ToString("0.##"):"--";
     int status=Check(watching.T,bounds,out var current);
     if(skillMode){
       void LimitRow(string label,string key,float v,int y){
         Add(label,muted,18,y,53);Btn("-",key+"-",72,y,32);
         Add(v.ToString("0.##"),plain,110,y,60);Btn("+",key+"+",171,y,32);
       }
       LimitRow("Min","min",bounds.Min,455);LimitRow("Max","max",bounds.Max,484);
       Btn("Step "+increment,"step",208,455,79);Btn("Cancel","cancel",291,455,76);
       Btn("Remove skill cap","uncap",208,484,159);
       float sw=(w-398)/2;
       Btn("Save for All","global",373,455,sw,true);Btn("Save for "+who,"personal",379+sw,455,sw,true);
       Btn("Reset global","clearGlobal",373,484,sw);Btn("Reset "+who,"clearPersonal",379+sw,484,sw);
       Btn("Default","default",18,510,88);
       Add(Short("Original "+Window(Source(watching.T))+"   /   "+current+"   /   "+Result(status),w-136),status==0?okStyle:status==2?muted:lowStyle,114,510,w-134);
     }else{
     Btn(dummy?"Opponent ON":"Opponent OFF","dummy",18,455,132,dummy);
     if(editing){
       Btn("-","minus",156,455,32);
       Add(chanceMode?factor.ToString("0.0")+"x":value,plain,193,455,58);
       Btn("+","plus",251,455,32);
       Btn("Cancel","cancel",289,455,78);
       float sw=(w-398)/2;
       Btn("Save for All","global",373,455,sw,true);
       Btn("Save for "+who,"personal",379+sw,455,sw,true);
       Add(chanceMode?"Chance weight   /   1x = normal":"Range   /   Default "+DefaultRange.ToString("0.##"),muted,18,484,252);
       Btn("Reset global","clearGlobal",373,484,sw);
       Btn("Reset "+who,"clearPersonal",379+sw,484,sw);
       Btn("Default","default",284,484,83);
     }else{
       if(adjustable)Btn("Edit Range","edit",156,455,118);
       Btn("Edit Chance","chance",280,455,122);
       Btn("Edit Skill","skill",408,455,104);
       Add(Short(p?.ModelStatus??"",w-540),muted,518,455,w-540);
       Add(Short(notice!=""?notice:"Skill "+Window(bounds)+"   /   "+current+"   /   "+Result(status)+"   /   Scroll to zoom",w-36),muted,18,484,w-36);
     }
     Add("Base "+value+"    /    Effective "+reach+"    /    Est. spacing "+gap+"    /    Weight "+factor.ToString("0.0")+"x",plain,18,510,w-36);
     }
     Add("Range   "+Status(data.Ranges,id)+"     |     Chance   "+Status(data.Chances,id)+"    |    Skill   "+SkillStatus(id)+(editing?(liveTrials?"     /     Live trial":"     /     Preview only"):""),muted,18,535,w-36);
     string info=!useSkills?"Custom skill requirements disabled in Meitou settings":!useRanges||!useChances?"Disabled in Meitou settings   /   "+(!useRanges?"Range edits  ":"")+(!useChances?"Chance edits":""):editing&&notice!=""?notice:showPeers?ShareInfo(id):"Personal edits take priority over global edits.";
     reportText=info;Add(Short(info,w-36),muted,18,559,w-36,24,"report");
     return root;
   }

   float mid=w/2;
   float labelX=target==null?20:20+step;
   Add(Short(team[member].Name,step*3-labelX+10),plain,labelX,58,step*3-labelX+10);
   Btn("<","source-",mid+6,58,30);Btn(">","source+",w-48,58,30);
   Add(Short("Source   /   "+mods[source],mid-94),plain,mid+40,58,mid-94);
   if(Beast)Add("Animal techniques   /   "+Short(target.Label,w-242),plain,18,92,w-36);
   else for(int i=0;i<8;i++)Btn(cats[i],"cat"+i,18+i*step,92,step-4,i==category);
   var list=List();int pages=Math.Max(1,(list.Length+Rows-1)/Rows);page=Math.Clamp(page,0,pages-1);
   float col=w*.32f;float sx=w-342;
   Add("ATTACK   /   CLIP",muted,18,121,col-20);Add("SOURCE / EDIT",muted,col,121,sx-col);Add("SKILL LIMITS",muted,sx,121,142);
   if(list.Length==0)Add("No matching attacks for this target and source.",muted,22,180,w-44);
   var blocked=Blocked();
   int row=0;
   foreach(var e in list.Skip(page*Rows).Take(Rows)){
    float y=148+row*35;
    if(row++%2==0)Add("",band,18,y,w-36,34,"",UiNodeKind.Panel);
    Add(Short(e.R.Name,col-24),plain,20,y,col-24,17);Add(Short(e.T.AnimName??"",col-24),muted,20,y+16,col-24,17);
    var req=useSkills?Saved(e.T):Source(e.T);
    int state=Check(e.T,req,out var stat);
    Add(Window(req),plain,sx,y,144,17);
    Add(Short(Result(state)+(state==2?"":" "+Level(e.T,out _)?.ToString("0.#")),144),state==0?okStyle:state==2?muted:lowStyle,sx,y+16,144,17);
    float sw=sx-col-4;Btn("Preview","view:"+e.R.StringId,w-190,y+4,84);
    Add(Short(e.R.DefinedBy,sw),plain,col,y,sw,17);Add(Short(e.R.ModifiedBy.LastOrDefault()??"Original",sw),muted,col,y+16,sw,17);
    bool on=!blocked.Contains(e.R.StringId);Btn(on?"[X] ON":"[ ] OFF","toggle:"+e.R.StringId,w-100,y+4,78,on);
   }
   Btn("<","page-",18,435,32);Add((page+1)+" / "+pages+"    ·    "+list.Length+" moves",plain,55,435,174);Btn(">","page+",231,435,32);
   Btn("Allow filtered","allow",w-420,435,132);Btn("Block filtered","exclude",w-282,435,132);Btn(target==null?"Reset fighter":"Reset target","reset",w-144,435,126);
   Add("NEW PRESET NAME",muted,18,468,192);Add("SAVED STYLES",muted,mid,468,190);
   Add(draft,field,18,493,mid-125,26,"",UiNodeKind.TextBox);Btn("Save","save",mid-101,493,88);
   Btn("<","preset-",mid,493,30);Btn(">","preset+",w-144,493,30);
   Add(Short(preset==""?"No presets":preset,mid-184),plain,mid+34,493,mid-184);Btn("Apply","apply",w-108,493,90);
   var allowed=(Beast?animalEntries.Where(x=>x.T.Animal==animalCode):entries.Where(x=>category==0||(x.T.Kinds&kinds[category])!=0)).Where(x=>!blocked.Contains(x.T.StringId));
   if(!allowed.Any(x=>Check(x.T,useSkills?Saved(x.T):Source(x.T),out _) is 0 or 2))
     Add("No enabled attacks meet the skill limits in this category. Check toggles and skill caps.",lowStyle,18,527,w-36);
   else Add(Short(target==null&&entries.All(x=>blocked.Contains(x.R.StringId))?"ALL MELEE ATTACKS BLOCKED    /    Reset fighter to restore attacks.":message,w-36),muted,18,527,w-36);
   Add(target==null?"ON allows a move when eligible. Filters affect all pages. Presets include all weapon categories.":"NPC rules only. A block in any matching group prevents the attack.",muted,18,551,w-36);
   return root;
 }
}
























