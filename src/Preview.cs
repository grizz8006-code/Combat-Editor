using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Diagnostics;
using System.Collections.Generic;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Characters;
using Meitou.Data.Gameplay;
using Meitou.Data.Ogre;
using Meitou.Data.Ui;
using V=System.Numerics.Vector3;
using Q=System.Numerics.Quaternion;
namespace CombatStyles;
public sealed partial class Preview {
 public static Preview Current;
 public readonly Dictionary<string,(OgreSkeleton rig,OgreAnimation clip)> bank=new(StringComparer.OrdinalIgnoreCase);
 public readonly List<string> errors=new();
 OgreSkeleton vanilla;
 Action<string> setPose;
 public string Stance="";
 OgreSkeleton creature;
 Preview human;
 float allowance=10,weaponLength,fists;
 public float EffectiveRange=>Distance+weaponLength*.5f;
 public float CenterDistance=>allowance+Math.Max(0,EffectiveRange);
 static float Radius(CharacterAppearance body)=>body?.Race?.GetFloat("pathfind footprint radius",4)??4;
 public Preview(CharacterAppearance animal,Preview other,float naturalLength){
   assets=other.assets;human=other;weaponLength=naturalLength;
   allowance=1.5f*Radius(animal)+Radius(other.cached);
   string path=assets.Find(animal.BodyMesh);
   if(!File.Exists(path))path=assets.Find(Path.GetFileName(animal.BodyMesh));
   var mesh=OgreMeshReader.ReadFile(path);
   var file=assets.Find(Path.GetFileName(mesh.SkeletonName));
   creature=OgreSkeletonReader.Read(File.ReadAllBytes(file));
   foreach(var clip in creature.Animations)if(clip.Length>0&&clip.Tracks.Count>0)bank.TryAdd(clip.Name,(creature,clip));
   V min=mesh.Bounds?.Min??new V(-10,0,-10),max=mesh.Bounds?.Max??new V(10,20,10);
   center=(min+max)*.5f;center.Y=Math.Max(9.8f,center.Y);
   scale=Math.Max(24,Math.Max(max.Y-min.Y+6,(max-min).Length()*.65f));
 }
 public Preview(GameDatabase db,bool female){
   var install=GameInstall.Locate();
   fists=db.Records.Values.FirstOrDefault(r=>r.Name=="FISTS"&&r.Ints.ContainsKey("length"))?.GetInt("length",0)??0;
   string folder=female?"female_skeleton":"male_skeleton";
   try{vanilla=OgreSkeletonReader.Read(File.ReadAllBytes(Path.Combine(install.DataDirectory,"character","meshes",folder,folder+".skeleton")));}catch(Exception){vanilla=null;}
   var locator=GameResources.For(install);assets=locator;
   var race=db.Find("17-gamedata.quack");
   var files=AnimationFiles.Of(db,race,null,female).Append(female?"female_skeleton.skeleton":"male_skeleton.skeleton");
   foreach(var file in files){
     try{
       string path=locator.Find(Path.GetFileName(file.Replace('/','\\')));
       if(string.IsNullOrEmpty(path)){errors.Add(file);continue;}
       var rig=OgreSkeletonReader.Read(File.ReadAllBytes(path));
       foreach(var clip in rig.Animations)if(clip.Length>0&&clip.Tracks.Count>0)bank.TryAdd(clip.Name,(rig,clip));
     }catch(Exception){errors.Add(file);}
   }
 }
 public record struct Face(V A,V B,V C,Vector4 Color,float Depth);
 readonly List<Face> faces=new(1000);
 readonly Stopwatch timer=new();
 public float rate=1,angle=-1.24f;
 float time,prior,span,scale;
 public bool Dummy;
 public float Distance,Zoom=1;
 float TargetZ=>CenterDistance;
 V Focus=>Dummy?new V(center.X,Math.Max(9.8f,center.Y),TargetZ*.5f):center;
 void Target(){
   if(!Dummy)return;
   var red=new V(.84f,.33f,.19f);
   V D(float x,float y,float z=0)=>new(x,y,TargetZ+z);
   Tube(D(0,0),D(0,.32f),3,2.8f,iron,16);
   Tube(D(0,.32f),D(0,.46f),2.8f,2.7f,red,16);
   Tube(D(0,.45f),D(0,16.9f),.45f,.4f,clay);
   Tube(D(0,8),D(0,11),1.7f,1.42f,iron);
   Tube(D(0,11),D(0,15.4f),1.42f,2.25f,red);
   Tube(D(0,15.4f),D(0,16.2f),2.25f,.96f,clay);
   Joint(D(0,17.7f),1.33f,clay);
   Tube(D(0,17.4f),D(0,18),1.35f,1.35f,red);
   for(int i=-1;i<=1;i+=2){
     Tube(D(i*1.9f,15),D(i*2.9f,12.6f),.71f,.56f,iron);
     Tube(D(i*2.9f,12.6f),D(i*2,14,-2),.57f,.43f,clay);
     Joint(D(i*2,14,-2),.65f,red);
     Tube(D(i*.92f,8.6f),D(i*1.65f,4.8f),.82f,.61f,clay);
     Tube(D(i*1.65f,4.8f),D(i*1.85f,.5f),.61f,.41f,iron);
   }
 }
 V center;
 public bool paused;
 float pitch=.21f;
 public string Weapon="";
 public string ClipName="";
 public bool Ready=>pose!=null;
 public float Duration=>span;
 struct Part { public V P;public Q R; }
 Part[] pose,opponent;
 Action<float> sample;
 int hip,head,neck,chest,lsh,rsh,lel,rel,lh,rh,lt,rt,lk,rk,lf,rf,ltoe,rtoe,prop;
 float speed;
 public bool Start(Mod.Entry e,WeaponKinds kind){
    pose=null;ClipName=e.T.AnimName;
    if(string.IsNullOrEmpty(ClipName)||!bank.TryGetValue(ClipName,out var src))return false;
    var bones=src.rig.Bones.OrderBy(b=>b.Handle).ToArray();
    int I(string n)=>Array.FindIndex(bones,b=>b.Name=="Bip01 "+n);
    hip=I("Pelvis");head=I("Head");neck=I("Neck");chest=I("Spine2");
    lsh=I("L UpperArm");rsh=I("R UpperArm");lel=I("L Forearm");rel=I("R Forearm");lh=I("L Hand");rh=I("R Hand");
    lt=I("L Thigh");rt=I("R Thigh");lk=I("L Calf");rk=I("R Calf");lf=I("L Foot");rf=I("R Foot");ltoe=I("L Toe0");rtoe=I("R Toe0");prop=I("Prop2");
    if(creature==null&&new[]{hip,head,neck,chest,lsh,rsh,lel,rel,lh,rh,lt,rt,lk,rk,lf,rf,ltoe,rtoe}.Min()<0)return false;
    for(int i=0;i<bones.Length;i++)if(bones[i].Handle!=i||bones[i].Parent>=i)return false;
    rigBones=bones.Select(b=>b.Name).ToArray();
    var tracks=src.clip.Tracks.ToDictionary(t=>(int)t.Bone);
    pose=new Part[bones.Length];span=src.clip.Length;speed=Math.Max(.1f,e.T.AnimSpeedMult);
    var mask=e.T.Kinds;
    if(kind==0||!mask.HasFlag(kind))kind=new[]{WeaponKinds.Unarmed,WeaponKinds.Katana,WeaponKinds.Sabre,WeaponKinds.Blunt,WeaponKinds.Heavy,WeaponKinds.Hacker,WeaponKinds.Polearm}.FirstOrDefault(k=>mask.HasFlag(k));
    Weapon=kind.ToString();
    sample=t=>{
      for(int i=0;i<bones.Length;i++){
       var b=bones[i];var pos=b.Position;var rot=b.Orientation;
       if(tracks.TryGetValue(i,out var tr)&&tr.KeyFrames.Count>0){
          var keys=tr.KeyFrames;int lo=0,hi=keys.Count-1;
          while(hi-lo>1){int mid=(lo+hi)/2;if(keys[mid].Time>t)hi=mid;else lo=mid;}
          var a=keys[lo];var z=keys[hi];float f=Math.Clamp((t-a.Time)/Math.Max(.00001f,z.Time-a.Time),0,1);
          pos+=V.Lerp(a.Translation,z.Translation,f);
          rot*=Q.Slerp(a.Rotation,z.Rotation,f);
       }
       if(b.Parent is ushort j){pos=pose[j].P+V.Transform(pos,pose[j].R);rot=pose[j].R*rot;}
       pose[i]=new Part{P=pos,R=Q.Normalize(rot)};
      }
    };
    if(creature!=null){Weapon="Animal";Restart();return true;}
    var attackTracks=tracks;
    setPose=stance=>{
      Stance=stance;
      var clip=vanilla?.Animations.FirstOrDefault(x=>x.Name==stance&&x.Tracks.Count>0);
      if(clip!=null){
        var names=vanilla.Bones.ToDictionary(b=>(int)b.Handle,b=>b.Name);
        var targets=rigBones.Select((name,i)=>(name,i)).ToDictionary(x=>x.name,x=>x.i,StringComparer.OrdinalIgnoreCase);
        tracks=clip.Tracks.Where(tr=>names.ContainsKey(tr.Bone)&&targets.ContainsKey(names[tr.Bone])).ToDictionary(tr=>targets[names[tr.Bone]]);
      }
      try{sample(clip==null?0:clip.Length*.18f);opponent=(Part[])pose.Clone();}
      finally{tracks=attackTracks;}
    };
    setPose(Guard(Weapon));
    V low=new(float.MaxValue),high=new(float.MinValue);
    for(int k=0;k<=40;k++){
       sample(span*k/40);
       foreach(int j in new[]{lf,rf,head,lh,rh,hip,lk,rk,lel,rel}){
         low=V.Min(low,P(j));high=V.Max(high,P(j));
       }
       if(Weapon!="Unarmed"){var end=P(rh)+Direction()*Length;low=V.Min(low,end);high=V.Max(high,end);}
    }
    center=(low+high)*.5f;scale=Math.Max(19,Math.Max(high.Y-low.Y+5,(high-low).Length()*.59f+4));
    Restart();return true;
 }
 V P(int i)=>pose[i].P;
 V Direction(){
   var v=P(rh)-P(lh);
   if((Weapon=="Heavy"||Weapon=="Polearm")&&v.Length()>.8f&&v.Length()<5f)return V.Normalize(v);
   return V.Transform(V.UnitY,pose[prop>=0?prop:rh].R);
 }
 float Length=>Weapon switch{"Heavy"=>13,"Polearm"=>13,"Blunt"=>7,"Hacker"=>9,_=>10};
 public void Restart(){time=prior=0;paused=false;timer.Restart();}
 public void Step(float by){paused=true;time=Math.Clamp(time+by*span,0,span);}
 public void Drag(Vector2 delta){angle+=delta.X*.012f;pitch=Math.Clamp(pitch+delta.Y*.01f,-1.4f,1.4f);}
 static readonly V light=V.Normalize(new V(-.45f,.8f,.55f));
 V View(V p)=>V.Transform(p-Focus,Q.CreateFromAxisAngle(V.UnitX,pitch)*Q.CreateFromAxisAngle(V.UnitY,angle));
 void Face3(V a,V b,V c,V color){
    a=View(a);b=View(b);c=View(c);
    V n=V.Cross(b-a,c-a);if(n.LengthSquared()<1e-8f)return;
    n=V.Normalize(n);if(n.Z<0)n=-n;
    float k=.43f+.63f*Math.Max(0,V.Dot(n,light));
    faces.Add(new Face(a,b,c,new Vector4(color*k,1),a.Z+b.Z+c.Z));
 }
 void Tube(V a,V b,float r,float s,V color,int sides=8){
    var axis=b-a;if(axis.LengthSquared()<.00001f)return;axis=V.Normalize(axis);
    var u=V.Normalize(V.Cross(axis,Math.Abs(axis.Z)<.9f?V.UnitZ:V.UnitX));var v=V.Cross(axis,u);
    V last=u;
    for(int i=1;i<=sides;i++){
       float t=MathF.Tau*i/sides;V cur=MathF.Cos(t)*u+MathF.Sin(t)*v;
       V a1=a+r*last,b1=b+s*last,a2=a+r*cur,b2=b+s*cur;
       Face3(a1,b1,b2,color);Face3(a1,b2,a2,color);Face3(a,a1,a2,color);Face3(b,b1,b2,color);last=cur;
    }
 }
 static readonly V gold=new(.92f,.63f,.29f),clay=new(.85f,.74f,.57f),iron=new(.32f,.34f,.35f),blue=new(.29f,.53f,.58f),steel=new(.88f,.91f,.89f);
 void Joint(V p,float r,V c){
   Tube(p-V.UnitY*r*.84f,p,r*.46f,r,c,6);Tube(p,p+V.UnitY*r*.84f,r,r*.46f,c,6);
 }
 void Side(int shoulder,int elbow,int hand,int thigh,int knee,int foot,int toe,V trim){
   Tube(P(chest),P(shoulder),.86f,.79f,iron);Joint(P(shoulder),.92f,trim);
   Tube(P(shoulder),P(elbow),.76f,.53f,clay);Joint(P(elbow),.55f,iron);
   Tube(P(elbow),P(hand),.63f,.41f,trim);Joint(P(hand),.57f,clay);
   Tube(P(hip),P(thigh),1,.87f,iron);Tube(P(thigh),P(knee),1.03f,.67f,clay);Joint(P(knee),.75f,iron);
   Tube(P(knee),P(foot),.76f,.46f,trim);Tube(P(foot),P(toe),.58f,.46f,iron);Joint(P(foot),.48f,iron);
 }
 public List<Face> Mesh(float fraction){
   sample(fraction*span);faces.Clear();Target();
   var waist=V.Lerp(P(hip),P(neck),.42f);
   Tube(P(hip),waist,1.52f,1.1f,iron);Tube(waist,V.Lerp(waist,P(neck),.82f),1.24f,1.98f,clay);
   Tube(P(chest),P(neck),1.25f,.69f,clay);Tube(P(neck),P(head),.65f,.62f,iron);
   var up=V.Normalize(P(head)-P(neck));var h=P(head)+up*.65f;
   Tube(h-up*1.03f,h+up*.22f,.84f,1.18f,clay);Tube(h+up*.22f,h+up*1.08f,1.19f,.69f,iron);Tube(h,h+up*.23f,1.2f,1.22f,gold);
   Side(lsh,lel,lh,lt,lk,lf,ltoe,blue);Side(rsh,rel,rh,rt,rk,rf,rtoe,gold);
   if(Weapon!="Unarmed"){
     V a=P(rh),d=Direction(),tip=a+d*Length;
     Tube(a-d*(Weapon=="Polearm"?6:2.3f),a+d*.88f,.18f,.18f,iron);
     if(Weapon=="Polearm"||Weapon=="Blunt"){
        Tube(a,tip-d*2,.19f,.18f,clay);Tube(tip-d*2,tip,Weapon=="Blunt"?.69f:.52f,Weapon=="Blunt"?.76f:.02f,steel);
     }else{
        Tube(a+d*.7f,a+d, .78f,.78f,gold);
        float r=Weapon=="Heavy"?.68f:Weapon=="Hacker"?.48f:.25f;
        Tube(a+d,tip-d*1.3f,r,r*.88f,steel);Tube(tip-d*1.3f,tip,r*.88f,.01f,steel);
     }
   }
   faces.Sort((a,b)=>a.Depth.CompareTo(b.Depth));return faces;
 }
 object renderer;
 Action<Vector2,Vector2,Vector2,Vector4> triangle;
 Action<Vector2,Vector2,float,Vector4> line;
 public void Draw(object rr,UiRect r){
   if(renderer!=rr){
     triangle=rr.GetType().GetMethod("Triangle").CreateDelegate<Action<Vector2,Vector2,Vector2,Vector4>>(rr);
     line=rr.GetType().GetMethod("Line").CreateDelegate<Action<Vector2,Vector2,float,Vector4>>(rr);renderer=rr;
   }
   float now=(float)timer.Elapsed.TotalSeconds;float dt=Math.Clamp(now-prior,0,.1f);prior=now;
   if(!paused)time=(time+dt*rate*speed)%span;
   
   float zoom=Math.Min(r.Height*.92f/scale,r.Width*.48f/scale);
   if(Dummy)zoom=Math.Min(zoom,Math.Min(r.Width*.92f/(TargetZ+20),r.Height*.91f/(scale+TargetZ*Math.Abs(MathF.Sin(pitch)))));
   zoom*=Zoom;
   Vector2 Project(V v)=>new(r.X+r.Width*.5f+v.X*zoom,r.Y+r.Height*.49f-v.Y*zoom);
   var grid=new Vector4(.31f,.28f,.22f,.45f);
   for(int i=-6;i<=6;i++){
     var o=new V(center.X,0,center.Z);
     line(Project(View(o+new V(i*3,0,-18))),Project(View(o+new V(i*3,0,18))),1,grid);
     line(Project(View(o+new V(-18,0,i*3))),Project(View(o+new V(18,0,i*3))),1,grid);
   }
   if(!DrawModel(r,zoom)&&creature==null)foreach(var f in Mesh(time/span))triangle(Project(f.A),Project(f.B),Project(f.C),f.Color);
   var start=new Vector2(r.X+6,r.Y+r.Height-5);
   line(start,start+new Vector2(r.Width-12,0),3,grid);
   line(start,start+new Vector2((r.Width-12)*time/span,0),3,new Vector4(gold,1));
 }
}









