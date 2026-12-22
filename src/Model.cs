using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Collections.Generic;
using Meitou.Data.Characters;
using Meitou.Data.Ogre;
using Meitou.Data.Ui;
using V=System.Numerics.Vector3;
using M=System.Numerics.Matrix4x4;
namespace CombatStyles;
public sealed partial class Preview {
 OgreScriptResources assets;
 string[] rigBones;
 public string ModelStatus="Training mannequin";
 record Piece(V[] rest,V[] points,uint[] ix,OgreBoneAssignment[] weights,int bone,M offset,V tint);
 List<Piece> parts=new();
 M[] inv,world,skin;
 int[] mapping;
 CharacterAppearance cached;
 string signature;
 static string Guard(string kind)=>kind switch{
   "Unarmed"=>"ma idle1","Polearm"=>"guard pole","Heavy"=>"guard6","Katana"=>"guard5","Sabre"=>"guard 1h","Hacker"=>"guard4",_=>"guard 1h"};
 static string Kind(CharacterPart p){
   if(p.Record==null)return "";
   int code=p.Record.GetInt("skill category animation override",21);
   if(code==21)code=p.Record.GetInt("skill category",21);
   return code switch{0=>"Katana",1=>"Sabre",2=>"Blunt",3=>"Heavy",4=>"Hacker",8=>"Polearm",_=>""};
 }
 public void Dress(CharacterAppearance a){
   var heldParts=a?.Parts.Where(p=>p.Point=="hands"&&(p.Shown==WeaponShown.Drawn||p.Shown==WeaponShown.BackDrawn)).ToArray();
   var hand=Weapon=="Unarmed"?null:heldParts?.FirstOrDefault(p=>Kind(p)==Weapon)??heldParts?.FirstOrDefault();
   if(creature==null){
     allowance=2.5f*Radius(a);
     weaponLength=Weapon=="Unarmed"?fists:hand?.Record?.GetInt("length",(int)Length)??Length;
   }
   bool back=hand?.Shown==WeaponShown.BackDrawn;
   string kind=hand==null?"Unarmed":Kind(hand);
   string guard=Guard(kind==""?Weapon:kind);
   if(creature==null&&guard!=Stance)setPose(guard);
  string key=Weapon+"|"+string.Join("|",rigBones);
  if(key==signature&&(a==cached||(a!=null&&cached!=null&&a.BodyMesh==cached.BodyMesh&&a.Parts.SequenceEqual(cached.Parts)))){cached=a;return;}
  cached=a;signature=key;parts.Clear();ModelStatus="Training mannequin";
  if(a==null)return;
  try{
   var file=assets.Find(a.Female?"female_skeleton.skeleton":"male_skeleton.skeleton");
   var bones=(creature??OgreSkeletonReader.Read(File.ReadAllBytes(file))).Bones.OrderBy(b=>b.Handle).ToArray();
   inv=new M[bones.Length];skin=new M[bones.Length];world=new M[pose.Length];
   mapping=bones.Select(b=>Array.IndexOf(rigBones,b.Name)).ToArray();
   for(int i=0;i<bones.Length;i++){
    var b=bones[i];var bind=M.CreateFromQuaternion(b.Orientation)*M.CreateTranslation(b.Position);
    if(b.Parent is ushort j)bind*=inv[j];
    inv[i]=bind;
   }
   for(int i=0;i<inv.Length;i++)M.Invert(inv[i],out inv[i]);
   bool Add(string path,CharacterPart part,V tint){
    int start=parts.Count;
    try{
     string found=assets.Find(path);
     if(!File.Exists(found))found=assets.Find(Path.GetFileName(path));
     var mesh=OgreMeshReader.ReadFile(found);
     int bone=-1;M offset=M.Identity;
     if(part?.Mode==AttachMode.Bone){
       if(!a.AttachmentPoints.TryGetValue(part.Point,out var at))return false;
       bone=Array.IndexOf(rigBones,at.Bone);if(bone<0)return false;
       offset=(part.Local??M.Identity)*M.CreateFromQuaternion(at.Rotation)*M.CreateTranslation(at.Position+part.PointOffset);
     }
     foreach(var sub in mesh.SubMeshes){
       var verts=(sub.UseSharedVertices?mesh.SharedVertexData:sub.VertexData).ReadPositions();
       var ix=sub.Indices.Indices;
       var weights=(sub.UseSharedVertices?mesh.BoneAssignments:sub.BoneAssignments).ToArray();
       if(ix.Length==0||ix.Any(x=>x>=verts.Length))continue;
       if(bone<0&&(weights.Length==0||weights.Any(w=>w.VertexIndex>=verts.Length||w.BoneIndex>=inv.Length)))continue;
       if(bone<0){
         var sums=new double[verts.Length];
         foreach(var b in weights)
           if(float.IsFinite(b.Weight)&&b.Weight>0)sums[b.VertexIndex]+=b.Weight;
         weights=weights.Where(b=>float.IsFinite(b.Weight)&&b.Weight>0)
           .Select(b=>new OgreBoneAssignment(b.VertexIndex,b.BoneIndex,(float)(b.Weight/sums[b.VertexIndex]))).ToArray();
         if(ix.Any(x=>sums[x]==0)){
           var valid=new List<uint>(ix.Length);
           for(int j=0;j+2<ix.Length;j+=3){
             if(sums[ix[j]]==0||sums[ix[j+1]]==0||sums[ix[j+2]]==0)continue;
             valid.Add(ix[j]);valid.Add(ix[j+1]);valid.Add(ix[j+2]);
           }
           ix=valid.ToArray();
           if(ix.Length==0)continue;
         }
       }
       parts.Add(new(verts,new V[verts.Length],ix,weights,bone,offset,tint));
     }
    }catch(Exception){}
    return parts.Count>start;
   }
   if(!Add(a.BodyMesh,null,new V(.86f,.64f,.45f)))return;
   bool missing=false,held=false;
   foreach(var p in a.Parts){
     bool show=p.Shown switch{WeaponShown.Always=>true,WeaponShown.Drawn=>hand!=null&&!back,WeaponShown.Sheathed=>hand==null||back,WeaponShown.BackDrawn=>back,WeaponShown.BackSheathed=>!back,WeaponShown.RangedSheathed=>true,_=>false};
     if(!show)continue;
     V tint=p.Slot switch{AttachSlot.Weapon=>new(.85f,.89f,.94f),AttachSlot.Hair or AttachSlot.Beard=>new(.32f,.23f,.16f),AttachSlot.Legs or AttachSlot.Boots=>new(.46f,.41f,.36f),AttachSlot.Body or AttachSlot.Hat=>new(.65f,.69f,.7f),_=>new(.55f,.45f,.32f)};
     if(!Add(p.Mesh,p,tint))missing=true;
     else if(p.Point=="hands")held=true;
   }
   ModelStatus=creature!=null?"Animal vs "+(human.cached?.Race?.Name??"human"):"Equipped model"+(missing?" (partial)":"")+(Weapon!="Unarmed"&&!held?" / no held weapon":"");
  }catch(Exception){parts.Clear();}
 }
 float[] depth=Array.Empty<float>();Vector4[] pixels=Array.Empty<Vector4>();
 int width,height;
 public bool Raster(int w,int h,float zoom,float t){
  if(parts.Count==0)return false;
  width=w;height=h;
  if(depth.Length!=w*h){depth=new float[w*h];pixels=new Vector4[w*h];}
  Array.Fill(depth,float.NegativeInfinity);
  sample(t*span);
  var camera=M.CreateTranslation(-Focus)*M.CreateRotationY(angle)*M.CreateRotationX(pitch)*M.CreateScale(zoom,-zoom,zoom)*M.CreateTranslation(w*.5f,h*.49f,0);
  if(Dummy&&human!=null){
     human.width=w;human.height=h;human.depth=depth;human.pixels=pixels;
     human.RenderBody(human.opponent,M.CreateRotationY(MathF.PI)*M.CreateTranslation(0,0,TargetZ)*camera,true);
     human.depth=Array.Empty<float>();human.pixels=Array.Empty<Vector4>();
  }else if(Dummy)RenderBody(opponent,M.CreateRotationY(MathF.PI)*M.CreateTranslation(0,0,TargetZ)*camera,true);
  RenderBody(pose,camera,false);
  return true;
 }
 void RenderBody(Part[] body,M camera,bool target){
  for(int i=0;i<body.Length;i++)world[i]=M.CreateFromQuaternion(body[i].R)*M.CreateTranslation(body[i].P);
  for(int i=0;i<inv.Length;i++)skin[i]=mapping[i]<0?M.Identity:inv[i]*world[mapping[i]];
  foreach(var p in parts){
    var points=p.points;
    if(p.bone>=0){
      var m=p.offset*world[p.bone]*camera;
      for(int i=0;i<points.Length;i++)points[i]=V.Transform(p.rest[i],m);
    }else{
      Array.Clear(points);
      foreach(var b in p.weights)points[b.VertexIndex]+=V.Transform(p.rest[b.VertexIndex],skin[b.BoneIndex])*b.Weight;
      for(int i=0;i<points.Length;i++)points[i]=V.Transform(points[i],camera);
    }
    var ix=p.ix;var tint=target?p.tint*new V(1,.81f,.74f):p.tint;
    for(int i=0;i+2<ix.Length;i+=3)Fill(points[ix[i]],points[ix[i+1]],points[ix[i+2]],tint);
  }
 }
 void Fill(V a,V b,V c,V tint){
  V lo=V.Min(a,V.Min(b,c)),hi=V.Max(a,V.Max(b,c));
  int x0=Math.Max(0,(int)MathF.Ceiling(lo.X)),x1=Math.Min(width-1,(int)hi.X);
  int y0=Math.Max(0,(int)MathF.Ceiling(lo.Y)),y1=Math.Min(height-1,(int)hi.Y);
  if(x1<x0||y1<y0)return;
  V u=b-a,v=c-a,n=V.Cross(u,v);
  if(MathF.Abs(n.Z)<.0001f)return;
  var col=new Vector4(tint*(.35f+.13f*MathF.Round(5*Math.Max(0,V.Dot(V.Normalize(n)*MathF.Sign(n.Z),new V(-.4f,-.7f,.58f))))),1);
  for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
    float s=((x-a.X)*v.Y-(y-a.Y)*v.X)/n.Z,r=((y-a.Y)*u.X-(x-a.X)*u.Y)/n.Z;
    if(s<0||r<0||r+s>1)continue;
    float z=a.Z+s*u.Z+r*v.Z;int k=y*width+x;
    if(z>depth[k]){depth[k]=z;pixels[k]=col;}
  }
 }
 bool DrawModel(UiRect r,float zoom){
   float step=Math.Max(1,r.Height/320f);
   if(!Raster((int)(r.Width/step),(int)(r.Height/step),zoom/step,time/span))return false;
   for(int y=0;y<height;y++)for(int x=0;x<width;){
     int k=y*width+x;int start=x++;
     if(float.IsNegativeInfinity(depth[k]))continue;
     var col=pixels[k];
     while(x<width&&!float.IsNegativeInfinity(depth[y*width+x])&&pixels[y*width+x]==col)x++;
     float row=r.Y+(y+.5f)*step;
     line(new(r.X+start*step,row),new(r.X+x*step,row),step+.05f,col);
   }
   return true;
 }
}








