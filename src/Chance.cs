using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Meitou.Data.Gameplay.Combat;
using Meitou.Simulation.Combat;
namespace CombatStyles;
public sealed partial class Mod {
 static volatile Dictionary<string,Dictionary<string,float>> chances=new();
 static volatile bool useRanges=true,useChances=true;
 public sealed class Options {
   [Meitou.Modding.Setting("Apply custom skill requirements",Hint="Use saved minimum and maximum skills. Disable to restore original limits without deleting edits.")]
   public bool ApplySkills {get=>useSkills;set{useSkills=value;sample=null;}}
   readonly Mod owner;
   internal Meitou.Modding.ModSettingsGroup Group;
   [Meitou.Modding.Setting("Editor preferences",Button="Restore defaults",Hint="Reset the six switches. Keeps combat edits, presets and blocked attacks.")]
   public Action Restore=>()=>{if(Group!=null)foreach(var item in Group.Settings)if(item.Kind==Meitou.Modding.ModSettingKind.Switch)item.Reset();};
   public Options(Mod mod){owner=mod;}
   [Meitou.Modding.Setting("Live edit trials",Hint="Apply unsaved adjustments during combat for the selected fighter or world target. Disable for preview only.")]
   public bool LiveTrials {get=>owner.liveTrials;set{owner.liveTrials=value;if(!value)trial=null;}}
   [Meitou.Modding.Setting("Show opponent on open",Hint="Start with a sparring partner when opening the editor.")]
   public bool ShowOpponent {get=>owner.showOpponent;set{owner.showOpponent=value;owner.dummy=value;owner.UpdateTarget();}}
   [Meitou.Modding.Setting("Show same-range chance report",Hint="Use the latest matching combat conditions while the preview is open.")]
   public bool ShowPeers {get=>owner.showPeers;set{owner.showPeers=value;sample=null;}}
   [Meitou.Modding.Setting("Editor window position",Button="Recenter",Hint="Move the editor to the middle of the screen. Keeps all combat edits.")]
   public Action Recenter=>()=>{owner.data.X=owner.data.Y=-1;owner.Save();};
   [Meitou.Modding.Setting("Apply custom attack ranges",Hint="Turn off to use the original combat ranges without erasing saved edits.")]
   public bool ApplyRanges {get=>useRanges;set{useRanges=value;sample=null;}}
   [Meitou.Modding.Setting("Apply custom attack weights",Hint="Turn off to restore native selection weights. Attack blocks still apply.")]
   public bool ApplyWeights {get=>useChances;set{useChances=value;sample=null;}}
 }
 record Context(string Scope,string[] Keys,CombatTechnique[] All,AttackQuery Query);
 static volatile Context context;
 static volatile string observe="";
 record Sample(string Scope,string Id,string Text);
 static volatile Sample sample;
 delegate float Pass(IReadOnlyList<CombatTechnique> all,in AttackQuery q,int category,float skill,bool hurt,Span<float> weights,ref float reach,ref int count);
 delegate float Kick(IReadOnlyList<CombatTechnique> all,in AttackQuery q,Span<float> weights,ref float reach);
 static T Bind<T>(string name) where T:Delegate {
   try{return typeof(TechniqueChooser).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)?.CreateDelegate<T>();}
   catch{return null;}
 }
 static readonly Pass pass=Bind<Pass>("Pass");
 static readonly Kick kick=Bind<Kick>("ArmOutKickPass");
 static bool Lookup(Dictionary<string,Dictionary<string,float>> db,string key,string id,out float value){
   value=0;return db.TryGetValue(key,out var row)&&row.TryGetValue(id,out value)&&float.IsFinite(value);
 }
 static float Factor(Dictionary<string,Dictionary<string,float>> db,string[] keys,string id,Trial live){
   if(live?.Chance==true&&live.Move==id)return live.Distance;
   foreach(var key in keys)if(Lookup(db,key,id,out float f))return Math.Clamp(f,.1f,10);
   return Lookup(db,Global,id,out float g)?Math.Clamp(g,.1f,10):1;
 }
 // Ask the client for its actual eligible weights, including fallback passes.
 // Preserve every reach group's original total before the client's final roll.
 static int Weighted(IReadOnlyList<CombatTechnique> all,in AttackQuery q,float roll,out float reach,string[] keys,Trial live,string scope,string focus){
   var db=chances;
   if(!useChances||pass==null||kick==null||(focus==null&&live?.Chance!=true&&!db.ContainsKey(Global)&&!keys.Any(db.ContainsKey)))
     return TechniqueChooser.ChooseAttack(all,in q,roll,out reach);
   float[] w=new float[all.Count];float max=1;int count=0;
   float total=pass(all,in q,q.Category,q.Skill,false,w,ref max,ref count);
   if(total<=0&&!q.Animal){
     total=pass(all,in q,5,q.UnarmedSkill,false,w,ref max,ref count);
     if(total<=0)total=pass(all,in q,5,q.UnarmedSkill,true,w,ref max,ref count);
   }
   if(count==0&&q.ArmOutKick&&!q.Animal)kick(all,in q,w,ref max);
   CombatTechnique[] adjusted=null;
   string report="Last combat conditions   /   Move ineligible or blocked";
   foreach(var group in Enumerable.Range(0,w.Length).Where(i=>w[i]>0).GroupBy(i=>all[i].AttackDistance)){
     var items=group.Select(i=>(i,f:Factor(db,keys,all[i].StringId,live))).ToArray();
     double before=items.Sum(x=>(double)w[x.i]),after=items.Sum(x=>w[x.i]*(double)x.f);
     if(!(after>0))continue;
     foreach(var x in items){
       var t=all[x.i];
       if(t.StringId==focus){
         string names=string.Join(", ",items.Where(y=>y.i!=x.i).Select(y=>all[y.i].AnimName));
         report=$"Last combat conditions   /   {w[x.i]*x.f/after:P1} of same range   /   "+(items.Length==1?"No peers":"Shared with "+names);
       }
       if(items.Length<2||before==after&&x.f==1)continue;
       adjusted??=all.ToArray();
       adjusted[x.i]=t with {Chance=(float)(t.Chance*x.f*before/after)};
     }
   }
   if(focus!=null)sample=new(scope,focus,report);
   return TechniqueChooser.ChooseAttack(adjusted??all,in q,roll,out reach);
 }
 bool chanceMode,showOpponent,liveTrials=true,showPeers=true;
 float factor;

 string Status(Dictionary<string,Dictionary<string,float>> db,string id){
   bool global=Lookup(db,Global,id,out _),local=Lookup(db,selected,id,out _);
   string who=target==null?"Pawn":"Target";
   return local?(global?who+" + Global":who):global?"Global":"Original";
 }
 string ShareInfo(string id){
   if(pass==null||kick==null)return "Chance unavailable on this client build.";
   if(Blocked().Contains(id))return "Blocked   /   No chance while disabled";
   var c=context;
   if(sample==null&&c!=null&&c.Scope==selected){
     var pending=skillMode?new Trial(selected,id,0,false,false,bounds):editing?new Trial(selected,id,chanceMode?factor:distance,false,chanceMode):null;
     Resolve(c.All,c.Query,0,out _,c.Keys,selected,id,pending);
   }
   var s=sample;
   if(s!=null&&s.Scope==selected&&s.Id==id)return s.Text;
   return "Awaiting combat check. Weight is shared only with eligible moves at the same range.";
 }
}





