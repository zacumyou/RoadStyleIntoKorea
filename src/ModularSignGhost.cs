using Colossal.Mathematics;
using Game.Rendering;
using Unity.Mathematics;
using UnityEngine;

namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  void DrawSignDraft(OverlayRenderSystem.Buffer overlay,float3 p,float3 travel,ManualDecalChoice c,bool blocked,float radius,bool arrowVisible=true,bool showSocket=true){
   if(!c.Stacked){DrawModularGhost(overlay,p,travel,c.Symbol,LampOffset(c),c.SocketHeight,blocked,radius,arrowVisible,showSocket);return;}
   var plan=assemblies.Get(c);
   var q=ChevronPolicy.Orientation(travel,default,false);
   float side=LampOffset(c)<0?-1:1;
   float3 Point(double x,double y,double z)=>p+math.rotate(q,new float3(side*(float)x,(float)y,(float)z)*.001f);
   var steel=new Color(.66f,.84f,.92f,.75f);
   var face=blocked?new Color(1,.18f,.13f,.86f):new Color(.38f,.83f,1,.78f);
   void Line(float3 a,float3 b,float width,Color color)=>overlay.DrawLine(color,new Line3.Segment(a,b),width);
   void Panel(double x,double y,SignBounds bounds,double z,bool triangle,bool round,Color tint){
    double height=bounds.Top+bounds.Bottom;
    for(int j=0;j<9;j++){
     double t=(j+.5)/9,w=bounds.Half*(triangle?1-t:round?System.Math.Sqrt(4*t*(1-t)):1);
     double row=y-bounds.Bottom+height*t;
     Line(Point(x-w,row,z),Point(x+w,row,z),(float)(height/9000),tint);
    }
   }
   Line(p,Point(0,plan.Lamp?4600:plan.Groups[plan.Count-1].Y+140,0),.09f,steel);
   if(plan.Lamp){
    Line(Point(0,4600,0),Point(400,4900,0),.08f,steel);
    Line(Point(400,4900,0),Point(plan.End,4900,0),.08f,steel);
   }
   for(int i=0;i<plan.Count;i++){
    var g=plan.Groups[i];double z=plan.Lamp?79:64;
    string name=ModularSignSpec.Face(g.Spec);
    bool triangle=name.StartsWith("CSKRWarning",System.StringComparison.Ordinal);
    bool round=!triangle&&!name.StartsWith("CSKRLED",System.StringComparison.Ordinal);
    var tint=!blocked&&i==Draft.Focus?new Color(.53f,1,1,.94f):face;
    Panel(g.X,g.Y,g.Face,z,triangle,round,tint);
    if(g.Drop==0)continue;
    if(plan.Lamp)Line(Point(g.X,g.Y,15),Point(g.X,g.Y-g.Drop,15),.075f,steel);
    Panel(g.X,g.Y-g.Drop,g.Extra,z,false,false,tint);
   }
   var tip=Point(0,140,700);
   Line(Point(0,140,3400),tip,.11f,face);
   Line(tip,Point(-400,140,1500),.11f,face);Line(tip,Point(400,140,1500),.11f,face);
  }
  // Draw in the same local frame as PaintModular. The arrow runs upstream to the sign.
  static void DrawModularGhost(OverlayRenderSystem.Buffer overlay,float3 position,float3 travel,int spec,float lampOffset,float socketHeight,bool blocked,float socketRadius,bool arrowVisible=true,bool showSocket=true){
   spec=ModularSignSpec.Normalize(spec);
   var rotation=ChevronPolicy.Orientation(travel,default,false);
   float3 WorldPoint(float x,float y,float z)=>position+math.rotate(rotation,new float3(x,y,z));
   var steel=new Color(.66f,.84f,.92f,.66f);
   var face=blocked?new Color(1f,.18f,.13f,.86f):new Color(.38f,.83f,1f,.72f);
   void Line(float3 a,float3 b,float width,Color color)=>overlay.DrawLine(color,new Line3.Segment(a,b),width);
   int mount=ModularSignSpec.Mount(spec);float scale=ModularSignSpec.Scale(spec);
   float x=mount==2?lampOffset:0;
   float h=mount==3?ModularPanelSpacing.SolarFace(spec):PanelHeight(mount,socketHeight);
   float front=mount==1?socketRadius+.045f:.07f;
   if(mount==1){
    if(showSocket)Line(WorldPoint(-.12f,h,socketRadius),WorldPoint(.12f,h,socketRadius),.095f,steel);
   }else Line(WorldPoint(0,0,0),WorldPoint(0,mount==2?h-.3f:mount==3?2.52f:h+.14f,0),.11f,steel);
   if(mount==2){
    Line(WorldPoint(0,h-.3f,0),WorldPoint(math.sign(x)*.38f,h,0),.095f,steel);
    Line(WorldPoint(math.sign(x)*.38f,h,0),WorldPoint(x,h,0),.085f,steel);
   }
   if(mount==3){
    Line(WorldPoint(-.26f,2.52f,0),WorldPoint(.26f,2.52f,0),.15f,steel);
    float middle=ModularPanelSpacing.SolarDiamond(spec),r=.30f*scale;
    for(int i=0;i<8;i++){
     float dy=r*((i+.5f)/4-1),w=r-math.abs(dy);
     Line(WorldPoint(-w,middle+dy,.064f),WorldPoint(w,middle+dy,.064f),r*.25f,face);
    }
   }
   int id=spec&255;
   string panel=id<ModularSignCatalog.Names.Length?ModularSignSpec.Face(spec):"";
   bool triangular=panel.StartsWith("CSKRWarning");
   bool round=!triangular&&!panel.StartsWith("CSKRLED")&&id!=ModularSignSpec.AutoLed;
   float bottom=ModularPanelSpacing.Bottom(spec);
   float panelHeight=bottom+ModularPanelSpacing.Top(spec);
   for(int i=0;i<9;i++){
    float v=(i+.5f)/9;
    float radius=scale*(round||triangular?.30f:.35f)*(triangular?1-v:round?math.sqrt(1-math.pow(2*v-1,2)):1);
    float y=h-bottom+v*panelHeight;
    Line(WorldPoint(x-radius,y,front),WorldPoint(x+radius,y,front),panelHeight/9,face);
   }
   if(((spec>>8)&255)!=0){
    float y=h-ModularPanelSpacing.Drop(spec);
    Line(WorldPoint(x-.30f*scale,y,front),WorldPoint(x+.30f*scale,y,front),2*ModularPanelSpacing.Extra(spec),face);
   }
   if(!arrowVisible)return;
   var arrow=new Color(.36f,.92f,1,.95f);
   var tip=WorldPoint(0,.14f,.7f);
   Line(WorldPoint(0,.14f,3.4f),tip,.11f,arrow);
   Line(tip,WorldPoint(-.40f,.14f,1.5f),.11f,arrow);
   Line(tip,WorldPoint(.40f,.14f,1.5f),.11f,arrow);
  }
 }
}
