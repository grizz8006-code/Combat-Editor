using System;
using System.Collections.Generic;
using System.Linq;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
namespace CombatStyles;
public sealed partial class Mod {
 public sealed record Limits(float Min,float Max);
 static volatile Dictionary<string,Dictionary<string,Limits>> skills=new();
 static volatile bool useSkills=true;
 bool skillMode;
 Limits bounds;
 int increment=1;
 IReadOnlyList<float> snapshot;
 string snapshotKey="";

 static Limits ReadLimits(Dictionary<string,Dictionary<string,Limits>> db,string scope,string id){
   if(scope!=null&&db.TryGetValue(scope,out var row)&&row.TryGetValue(id,out var v)&&v!=null&&
      float.IsFinite(v.Min)&&float.IsFinite(v.Max)&&v.Min<=v.Max)return v;
   return null;
 }
 static Limits Source(CombatTechnique t)=>new(t.MinSkill,t.MaxSkill);
 Limits Saved(CombatTechnique t){
   var own=ReadLimits(data.Skills,selected,t.StringId);
   if(own!=null)return own;
   var c=context;
   if(c!=null&&c.Scope==selected){
     int ix=Array.IndexOf(c.Keys,selected);
     for(int i=ix+1;i<c.Keys.Length;i++){
       var inherited=ReadLimits(data.Skills,c.Keys[i],t.StringId);
       if(inherited!=null)return inherited;
     }
   }
   return ReadLimits(data.Skills,Global,t.StringId)??Source(t);
 }
 string SkillStatus(string id){
   bool g=ReadLimits(data.Skills,Global,id)!=null,l=ReadLimits(data.Skills,selected,id)!=null;
   return l?(target==null?"Pawn":"Target")+(g?" + Global":""):g?"Global":"Original";
 }
 static readonly StatsEnumerated[] stats={StatsEnumerated.Katanas,StatsEnumerated.Sabres,StatsEnumerated.Blunt,StatsEnumerated.HeavyWeapons,StatsEnumerated.Hackers,StatsEnumerated.MartialArts,StatsEnumerated.Polearms};
 static readonly WeaponKinds[] weaponFlags={WeaponKinds.Katana,WeaponKinds.Sabre,WeaponKinds.Blunt,WeaponKinds.Heavy,WeaponKinds.Hacker,WeaponKinds.Unarmed,WeaponKinds.Polearm};
 float? Level(CombatTechnique t,out string label){
   label="Skill";
   var c=context;
   var mask=category>0&&!Beast?t.Kinds&kinds[category]:t.Kinds;
   if(c!=null&&c.Scope==selected){
     int cat=c.Query.Category;
     if(Beast&&cat==t.Animal||!Beast&&(cat==8||cat>=0&&cat<=5)&&(mask&weaponFlags[cat==8?6:cat])!=0){
       label="Last combat";return c.Query.Skill;
     }
     if(!Beast&&mask==WeaponKinds.Unarmed){label="Last unarmed";return c.Query.UnarmedSkill;}
   }
   if(target!=null||snapshotKey!=selected||snapshot==null)return null;
   int index=-1;
   for(int i=0;i<weaponFlags.Length;i++)if((mask&weaponFlags[i])!=0){
     if(index>=0)return null;
     index=i;
   }
   if(index<0||(int)stats[index]>=snapshot.Count)return null;
   label=stats[index].ToString();return snapshot[(int)stats[index]];
 }
 static string Window(Limits v)=>v.Min.ToString("0.##")+" to "+(v.Max.ToString("0.##"));
 int Check(CombatTechnique t,Limits v,out string note){
   var n=Level(t,out string label);
   note=n.HasValue?label+" "+n.Value.ToString("0.##"):"Skill unknown";
   if(!n.HasValue)return 2;
   return n.Value<v.Min?-1:n.Value>v.Max?1:0;
 }
 static string Result(int code)=>code switch{-1=>"Too low",1=>"Over cap",0=>"Skill OK",_=>"Unchecked"};
 void SkillAction(string cmd){
   string id=watching.R.StringId;
   if(cmd=="skill"){editing=skillMode=true;chanceMode=false;notice="";increment=1;return;}
   if(cmd=="cancel"){CancelTrial();return;}
   if(cmd is "global" or "personal" or "clearGlobal" or "clearPersonal"){
     string key=cmd is "global" or "clearGlobal"?Global:selected;
     var old=data.Skills.GetValueOrDefault(key);
     var row=old==null?new Dictionary<string,Limits>():new Dictionary<string,Limits>(old);
     if(cmd.StartsWith("clear"))row.Remove(id);else row[id]=bounds;
     if(row.Count==0)data.Skills.Remove(key);else data.Skills[key]=row;
     Save();
     if(!saved){if(old==null)data.Skills.Remove(key);else data.Skills[key]=old;Publish();notice="Could not save skill edits.";return;}
     CancelTrial();notice=cmd.StartsWith("clear")?"Skill override removed":"Skill requirements saved";return;
   }
   switch(cmd){
     case "step":increment=increment==1?5:increment==5?10:1;return;
     case "min-":case "min+":bounds=bounds with {Min=Math.Min(bounds.Max,Math.Clamp(bounds.Min+(cmd=="min+"?increment:-increment),-100,999))};break;
     case "max-":case "max+":bounds=bounds with {Max=Math.Max(bounds.Min,Math.Clamp(bounds.Max+(cmd=="max+"?increment:-increment),-100,999))};break;
     case "uncap":bounds=bounds with {Max=Math.Max(999,bounds.Max)};break;
     case "default":bounds=Source(watching.T);break;
     default:return;
   }
   notice="";sample=null;trial=liveTrials?new Trial(selected,id,0,false,false,bounds):null;
 }
}


