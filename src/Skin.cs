using System;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using HarmonyLib;
using Meitou.Game.Ui;
using Meitou.Data.Ui;
using Meitou.Game.Ui.Kit;

namespace CombatStyles {
 internal static class NativeMapSkin {
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static readonly Assembly Client=typeof(UiNode).Assembly;
    static readonly Type Canvas=Client.GetType("Meitou.Game.Ui.Kit.KitCanvas");
    static readonly MethodInfo Paper=Canvas.GetMethod("PaperCard",All), Forged=Canvas.GetMethod("ForgedPlate",All), Text=Canvas.GetMethod("DrawCenteredText",All);
    static readonly PropertyInfo Tokens=Canvas.GetProperty("Tokens",All), Renderer=Canvas.GetProperty("Renderer",All);
    static readonly MethodInfo Push=Renderer.PropertyType.GetMethod("PushClip",All), Pop=Renderer.PropertyType.GetMethod("PopClip",All);
    static bool attempted;
    internal static void Install(){
        if(attempted)return;
        attempted=true;
        try{
            var h=new Harmony("CombatStyles");
            var renderer=Client.GetType("Meitou.Game.Ui.Hud.MeitouControlPainter").GetMethods(All).Single(m=>m.Name=="PaintControl"&&m.GetParameters().Length==10&&m.GetParameters()[3].ParameterType==typeof(UiControl));
            h.Patch(renderer,prefix:Patch(nameof(Paint))); ModPointer.Install(h);
        }catch(Exception e){Console.Error.WriteLine("Chronicle atlas fallback: "+e.Message);}
    }
    static HarmonyMethod Patch(string name)=>new HarmonyMethod(typeof(NativeMapSkin).GetMethod(name,All));
    static bool Paint(object __0,UiControl __3,UiRect __4,Vector2 __6,string __7,float __8){
        string mode=__3.Skin;
        if(mode=="CombatStylesStage"){
           var scene=Preview.Current;
           if(scene==null||!scene.Ready)return false;
           var frame=__3.Bounds;var canvas=Renderer.GetValue(__0);
           Push.Invoke(canvas,new object[]{(__3.Clip??__4).Intersect(__4)});
           try{ModPointer.Stage(scene,frame.Intersect((__3.Clip??__4).Intersect(__4)));scene.Draw(canvas,frame);}catch(Exception e){Preview.Current=null;Console.Error.WriteLine("Meitou Combat Editor preview: "+e.Message);}finally{Pop.Invoke(canvas,null);}
           return false;
        }
        bool header=mode=="CombatStylesHeader",selected=mode=="CombatStylesSelected";
        if(!header&&!selected&&mode!="CombatStylesButton")return true;
        if(header?__3.Type!="Widget":__3.Type!="Button")return true;
        var r=__3.Bounds;
        var clip=(__3.Clip??__4).Intersect(__4);
        if(r.Width<=0||r.Height<=0||clip.Width<=0||clip.Height<=0)return false;
        var token=(UiTokens)Tokens.GetValue(__0);
        float s=__8>0?__8:1, radius=token.RadiusButton*s;
        bool enabled=__3.Enabled;
        bool over=!header&&enabled&&r.Contains(__6.X,__6.Y)&&clip.Contains(__6.X,__6.Y);
        bool down=!header&&enabled&&ModPointer.Held(r,clip); if(down)over=true;
        var face=down?new UiRect(r.X,r.Y+s,r.Width,r.Height):r;
        var renderer=Renderer.GetValue(__0);
        Push.Invoke(renderer,new object[]{clip});
        try{
            if(header||(selected&&!down))Paper.Invoke(__0,new object[]{face,radius,1.02f,false});
            else Forged.Invoke(__0,new object[]{face,radius,over?1f:0f,over,down,false,!enabled});
            if(!header&&!string.IsNullOrWhiteSpace(__3.Caption)){
                var ink=selected&&!down?token.Secondary:over?token.PaperLight:token.Main;
                if(!enabled)ink.W*=.55f;
                Text.Invoke(__0,new object[]{__3.Caption,face,Math.Clamp(Math.Min(12*s,face.Width*1.65f/Math.Max(1,__3.Caption.Length)),9*s,12*s),ink,(selected?.7f:.6f)*s,true});
            }
        }finally{Pop.Invoke(renderer,null);}
        return false;
    }
 }
}









