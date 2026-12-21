using System;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;



using Meitou.Game.Ui;
using Meitou.Data.Ui;

namespace CombatStyles
{
    public static class Layout
    {
        public static float WindowWidth(float original,bool enabled) => enabled?960f:original;
        public static float WindowHeight(float original,bool enabled) => enabled?660f:original;

        private static readonly Vector4 Ivory = new Vector4(.85f,.82f,.73f,1);
        private static readonly Vector4 DarkInk = new Vector4(.13f,.10f,.08f,1);
        private static readonly ConditionalWeakTable<UiRegistration, Palette> Palettes = new();

        private sealed class Palette
        {
            public readonly string Clear, Shadow, ShadowNear, Edge, Border, Fill, Rule, Band,
                Text, Muted, Heading, Primary, Secondary, Button, Paper, Header, PaperCorner;
            private readonly string[] dots;
            public Palette(UiRegistration r)
            {
                Clear = Add(r,"clear",Vector4.Zero);
                Shadow = Add(r,"shadow",new Vector4(.018f,.014f,.012f,.10f));
                ShadowNear = Add(r,"shadowNear",new Vector4(.018f,.014f,.012f,.16f));
                Edge = Add(r,"edge",new Vector4(.039f,.032f,.027f,1));
                Border = Add(r,"border",new Vector4(.24f,.22f,.18f,1));
                Fill = Add(r,"fill",new Vector4(26f/255f,23f/255f,22f/255f,1));
                Rule = Add(r,"rule",new Vector4(.20f,.18f,.15f,1));
                Band = Add(r,"band",new Vector4(.17f,.15f,.12f,1));
                Text = Add(r,"label",Vector4.Zero,text:Ivory);
                Muted = Add(r,"muted",Vector4.Zero,text:new Vector4(.71f,.67f,.59f,1));
                Heading = Add(r,"heading",Vector4.Zero,text:DarkInk,scale:1.08f);
                Paper = Add(r,"paper",new Vector4(.55f,.50f,.42f,1), "CombatStylesHeader");
                PaperCorner = Add(r,"paperCorner",new Vector4(.51f,.46f,.39f,1));
                Header = Add(r,"barTitle",Vector4.Zero,text:DarkInk,align:"Right VCenter");
                Button = Add(r,"button",new Vector4(.16f,.14f,.12f,1),"CombatStylesButton",new Vector4(.88f,.84f,.75f,1),.84f,"Center VCenter");
                Primary = Add(r,"primary",new Vector4(.58f,.53f,.46f,1),"CombatStylesSelected",DarkInk,.87f,"Center VCenter");
                Secondary = Add(r,"secondary",new Vector4(.16f,.14f,.12f,1),"CombatStylesButton",new Vector4(.88f,.84f,.75f,1),.84f,"Center VCenter");
                dots = new[] {new Vector4(.74f,.62f,.40f,1),new Vector4(.68f,.36f,.29f,1),
                    new Vector4(.46f,.62f,.73f,1),new Vector4(.53f,.62f,.42f,1),
                    new Vector4(.68f,.53f,.37f,1),new Vector4(.67f,.51f,.64f,1)}
                    .Select((color,i)=>Add(r,"dot"+i,color)).ToArray();
            }
            public string Dot(int row) => dots[row % dots.Length];
        }

        private static string Add(UiRegistration r, string key, Vector4 fill, string skin = "",
            Vector4? text = null, float scale = .94f, string align = "Left VCenter")
            => r.RegisterStyle("combatstyles.design."+key,new UiStyle {
                Background=fill, Skin=skin, Text=text??Ivory, TextScale=scale, TextAlign=align,
                TextPadding=new UiInsets(0,0,0,0)
            });

        private static Action<UiNode,T> Setter<T>(string property)
            => typeof(UiNode).GetProperty(property).SetMethod.CreateDelegate<Action<UiNode,T>>();
        private static readonly Action<UiNode,UiPlacement> SetPlacement=Setter<UiPlacement>(nameof(UiNode.Placement));
        private static readonly Action<UiNode,string> SetStyle=Setter<string>(nameof(UiNode.Style));
        private static readonly Action<UiNode,string> SetText=Setter<string>(nameof(UiNode.Text));
        private static readonly Action<UiNode,Vector4?> SetColour=Setter<Vector4?>(nameof(UiNode.TextColour));

        private static void Place(UiNode n,float x,float y,float w,float h)
            => SetPlacement(n,new UiPlacement(Math.Max(0,w),Math.Max(0,h),x,y,null,null));

        private static UiNode Element(UiNode root,string key,string style,float x,float y,float w,float h,string text=null)
        {
            var n=new UiNode(root.Id+".design."+key,text==null?UiNodeKind.Panel:UiNodeKind.Label) {
                Style=style, Text=text??"", Pickable=false, Pointer=UiPointerEvents.None
            };
            Place(n,x,y,w,h);
            return n;
        }

        private static void RoundPlate(UiNode root, List<UiNode> layers, string id, string style,
            float x,float y,float w,float h,float radius)
        {
            if(w<=0||h<=0) return;
            radius=Math.Min(radius,Math.Min(w,h)/2);
            const int steps=5;
            float band=radius/steps;
            for(int j=0;j<steps;j++){
                float dy=radius-(j+.5f)*band;
                float inset=radius-MathF.Sqrt(radius*radius-dy*dy);
                layers.Add(Element(root,id+"t"+j,style,x+inset,y+j*band,w-2*inset,band));
                layers.Add(Element(root,id+"b"+j,style,x+inset,y+h-(j+1)*band,w-2*inset,band));
            }
            layers.Add(Element(root,id,style,x,y+radius,w,h-2*radius));
        }

        private static void Frame(UiNode root, Palette p, float s)
        {
            float w=root.Placement.Width.Pixels, h=root.Placement.Height.Pixels;
            SetStyle(root,p.Clear);
            var layers=new List<UiNode>();
            void Plate(string id,string style,float inset,float radius)
            {
                float d=inset*s;
                RoundPlate(root,layers,id,style,d,d,w-2*d,h-2*d,radius*s);
            }
            Plate("shadowSoft",p.Shadow,0,10);
            Plate("shadowMiddle",p.Shadow,1.5f,8.5f);
            Plate("shadowNear",p.ShadowNear,3,7);
            Plate("edge",p.Edge,5,5);
            Plate("stroke",p.Border,6,4);
            Plate("inset",p.Edge,7,3);
            Plate("field",p.Fill,8,2);
            root.Children.InsertRange(0,layers);
        }

public static void Decorate(UiNode n,UiRegistration r){Frame(n,Palettes.GetValue(r,k=>new Palette(k)),1);NativeMapSkin.Install();} }}

