using System;
using System.Reflection;
using System.Numerics;
using HarmonyLib;
using Meitou.Game.Ui;
using Meitou.Data.Ui;
using Meitou.Game.Host.Input;
internal static class ModPointer {
 static bool installed,left;
 static Vector2 start,point;
 static readonly Type loop=typeof(UiNode).Assembly.GetType("Meitou.Game.Host.GameLoop");
 static readonly MethodInfo pixels=AccessTools.Method(loop,"Pixels");
 internal static Func<Vector2,float,bool> ScrollList;
 static bool Wheel(Vector2 __0,float __1,ref bool __result){
    if(shown!=null&&shown==CombatStyles.Preview.Current&&area.Contains(__0.X,__0.Y))
        shown.Zoom=Math.Clamp(shown.Zoom*MathF.Pow(1.13f,Math.Clamp(__1,-4,4)),.4f,4f);
    else if(ScrollList?.Invoke(__0,__1)!=true)return true;
    __result=true;return false;
 }
 internal static void Install(Harmony h){
   if(installed)return;
   installed=true;
   var wheel=AccessTools.Method(typeof(UiNode).Assembly.GetType("Meitou.Game.PlayerInterface"),"UiScroll",new[]{typeof(Vector2),typeof(float)});
   if(wheel!=null)h.Patch(wheel,prefix:new HarmonyMethod(typeof(ModPointer),nameof(Wheel)));
   foreach(var pair in new[]{("PointerDown","Down"),("PointerUp","Up"),("OnMouseMove","Move")})
      h.Patch(AccessTools.Method(loop,pair.Item1),prefix:new HarmonyMethod(typeof(ModPointer),pair.Item2));
 }
 internal static bool Held(UiRect r,UiRect clip)=>left&&r.Contains(start.X,start.Y)&&clip.Contains(start.X,start.Y)&&r.Contains(point.X,point.Y)&&clip.Contains(point.X,point.Y);
#if STYLES
 static CombatStyles.Preview shown,grab;
 static UiRect area;
 static Vector2 previous;
 internal static void Stage(CombatStyles.Preview scene,UiRect rect){shown=scene;area=rect;}
 internal static void Clear(){grab=shown=null;}
#endif
 static bool Down(MouseButton? __0,Vector2 __1){
   if(__0==MouseButton.Left){left=true;start=point=__1;}
#if STYLES
   if(__0==MouseButton.Middle){
     grab=null;
     if(shown!=null&&shown==CombatStyles.Preview.Current&&area.Contains(__1.X,__1.Y)){
       grab=shown;previous=__1;return false;
     }
   }
#endif
   return true;
 }
 static bool Up(MouseButton? __0){
   if(__0==MouseButton.Left)left=false;
#if STYLES
   if(__0==MouseButton.Middle&&grab!=null){grab=null;return false;}
#endif
   return true;
 }
 static void Move(object __instance,Vector2 __1){
   if(!left
#if STYLES
    &&grab==null
#endif
   )return;
   Vector2 p=(Vector2)pixels.Invoke(__instance,new object[]{__1});
   Motion(p);
 }
 static void Motion(Vector2 p){
   point=p;
#if STYLES
   if(grab!=null&&grab==CombatStyles.Preview.Current){grab.Drag(p-previous);previous=p;}
#endif
 }
}


