using System;
using System.Linq;
using System.Collections.Generic;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Gameplay;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Data.Gameplay.Combat;
using Meitou.Data.Ui;
using Meitou.Simulation;
using Meitou.Simulation.Combat;
namespace CombatStyles;
public sealed partial class Mod {
 record Target(string Key,string Label,GameRecord Record,int Group);
 Target[] catalog;
 Target target;
 bool browsing;
 string search="",searchAction;
 Target[] matchesCache;
 string lastQuery;
 int lastGroup=-2;
 int group=-1,first,animalCode;
 string[] labels={"Generic NPCs","Unique NPCs","Squads","Factions","Animals"};
 CharacterAppearance sparring;
 Preview beast,partner;
 float naturalLength;
 Preview BeastPreview(Entry move){
   if(look==null||sparring==null)return null;
   if(beast==null){
     int sex=sparring.Female?1:0;
     partner=banks[sex]??=new Preview(database,sparring.Female);
     var poseMove=entries.FirstOrDefault(x=>x.T.Kinds.HasFlag(WeaponKinds.Unarmed)&&partner.bank.ContainsKey(x.T.AnimName??""));
     if(poseMove==null||!partner.Start(poseMove,WeaponKinds.Unarmed))return null;
     partner.Dress(sparring);
     beast=new Preview(look,partner,naturalLength);
   }
   if(!beast.Start(move,0))return null;
   beast.Dress(look);
   return beast.ModelStatus.StartsWith("Animal")?beast:null;
 }
 Entry[] animalEntries;
 UiRect listBounds;
 const int Visible=12;
 bool Beast=>target?.Group==4;
 static string Tag(int g,string id)=>(g<2?"npc/":g==2?"squad/":g==3?"faction/":"animal/")+id;
 void Catalog(){
   matchesCache=null;
   var rows=new List<Target>();
   foreach(var r in database.Records.Values){
     int g=r.Type.ToString() switch{
       "Character"=>r.GetBool("unique",false)?1:0,
       "SquadTemplate" or "UniqueSquadTemplate"=>2,"Faction"=>3,"AnimalCharacter"=>4,_=>-1};
     if(g<0)continue;
     rows.Add(new(Tag(g,r.StringId),string.IsNullOrWhiteSpace(r.Name)?r.StringId:r.Name,r,g));
   }
   catalog=rows.OrderBy(t=>t.Label,StringComparer.OrdinalIgnoreCase).ThenBy(t=>t.Key).ToArray();
   animalEntries=database.Records.Values.Where(r=>r.Type.ToString()=="CombatTechnique")
    .Select(r=>new Entry(r,CombatTechnique.From(r))).Where(e=>e.T.Animal>=9&&!e.T.Disabled&&!e.T.IsBlock&&!e.T.IsDodge)
    .OrderBy(e=>e.R.Name).ToArray();
 }
 Target[] Results(){
   if(matchesCache!=null&&lastQuery==search&&lastGroup==group)return matchesCache;
   lastQuery=search;lastGroup=group;
   return matchesCache=catalog.Where(t=>(group<0||t.Group==group)&&(search.Length==0||
   (t.Label+" "+t.Record.DefinedBy+" "+t.Record.StringId).Contains(search,StringComparison.OrdinalIgnoreCase))).ToArray();
 }
 bool Scroll(System.Numerics.Vector2 at,float delta){
   if(!open||!browsing||!listBounds.Contains(at.X,at.Y)||delta==0)return false;
   first=Math.Clamp(first-Math.Sign(delta)*3,0,Math.Max(0,Results().Length-Visible));return true;
 }
 void Personal(){
    Leave();target=null;browsing=false;beast=partner=null;sparring=null;look=null;selected="";team=Array.Empty<Member>();page=source=category=0;
 }
 CharacterAppearance RandomHuman(){
   var playable=database.Records.Values.Where(r=>r.Type.ToString()=="Race"&&r.GetBool("playable",false)
     &&!string.IsNullOrEmpty(r.GetPath("male mesh"))).Select(r=>r.StringId).ToHashSet();
   var options=new CharacterOptions{AllowedRaces=playable,Seed=Random.Shared.Next()};
   foreach(var t in catalog.Where(x=>x.Group==0&&!x.Record.GetBool("named",false)).OrderBy(_=>Random.Shared.Next()).Take(40)){
     try{
       var a=CharacterAppearance.Build(database,GameInstall.Locate().Root,t.Record.StringId,options);
       if(a?.Race!=null&&playable.Contains(a.Race.StringId)&&!string.IsNullOrEmpty(a.BodyMesh))return a;
     }catch(Exception){}
   }
   return null;
 }
 void SelectTarget(Target t){
   Personal();target=t;string title=t.Label;
   if(Beast){
     animalCode=-1;
     try{
       var weaponId=AnimalData.From(t.Record).WeaponId;
       var weapon=string.IsNullOrEmpty(weaponId)?null:database.Find(weaponId);
       animalCode=weapon?.GetInt("skill category",-1)??-1;
       look=CharacterAppearance.BuildAnimal(database,GameInstall.Locate().Root,t.Record);
       naturalLength=weapon?.GetInt("length",0)??0;
       sparring=RandomHuman();
     }catch(Exception){}
   }else{
     GameRecord model=t.Record;
     if(t.Group>=2){
       IEnumerable<GameRecord> Members(GameRecord r)=>new[]{"leader","squad","squad2"}.SelectMany(k=>r.GetReferences(k)).Select(x=>database.Find(x.TargetStringId)).Where(x=>x?.Type.ToString()=="Character");
       var squads=t.Group==2?new[]{t}:catalog.Where(x=>x.Group==2&&x.Record.GetReferences("faction").Any(y=>y.TargetStringId==t.Record.StringId));
       model=squads.SelectMany(x=>Members(x.Record)).FirstOrDefault();
     }
     try{if(model!=null)look=CharacterAppearance.Build(database,GameInstall.Locate().Root,model.StringId,new CharacterOptions{Seed=1});}catch(Exception){}
   }
   female=look?.Female??false;
   selected=t.Key;team=new[]{new Member(selected,title)};message=labels[t.Group]+" / "+title;
 }
 bool WorldAction(string a){
   if(a=="world"){browsing=true;return true;}
   if(a=="player"){Personal();return true;}
   if(!browsing)return false;
   if(a=="return")browsing=false;
   if(a=="clear"){search="";first=0;}
   if(a.StartsWith("group:")){group=int.Parse(a.Substring(6));first=0;}
   if(a.StartsWith("choose:")){var row=catalog.FirstOrDefault(t=>t.Key==a.Substring(7));if(row!=null)SelectTarget(row);}
   if(a=="more"||a=="less")first=Math.Clamp(first+(a=="more"?Visible:-Visible),0,Math.Max(0,Results().Length-Visible));
   return true;
 }
 static string[] Scopes(CharacterCold a,World w,CombatSystem sys){
    var record=a.Animal?.StringId??a.RecordId;
    var squad=w?.Squads?.Find(a.SquadId)?.TemplateId;
    var faction=sys?.Relations?.FactionOf(a.Faction)?.Id;
    return new[]{Tag(a.Animal==null?0:4,record),Tag(2,squad),Tag(3,faction)};
 }
}




