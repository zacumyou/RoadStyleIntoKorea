using Colossal.Serialization.Entities;using Unity.Entities;using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Placement instructions only; rendered entities remain transient.
 public struct ManualDecalChoice:IBufferElementData,ISerializable {
  internal const int BridgeJoint=11, Chevron=12, Modular=13, ChevronGap=14;
  internal static bool IsTransverse(int kind)=>kind==8||kind==BridgeJoint;
  // Road chevrons use v9 Direction.x for driver-right metres, Direction.y=2 reads placement-time offsets. Older rows never follow wall edits.
  public bool AutomaticSign;
  // Junction hits can extend beyond the end of the owning road's curve.
  public float SignAlong;
  public int Kind,Symbol;public float T,Offset,Height,Width;public bool Reverse;public bool NodePlacement;public float3 LocalPosition,Direction;
  // Direction is otherwise only used by node decals. Road-mounted sockets
  // store metres above the host here, keeping both v10 and v12 record sizes.
  // Zero on older saves means the original 1.8 m mounting height.
  internal float SocketHeight {
   get=>Kind==Modular&&ModularSignSpec.Mount(Symbol)==1&&math.isfinite(Direction.y)&&Direction.y>0&&Direction.y<=64?Direction.y:1.8f;
   set=>Direction.y=value;
  }
  // v13 uses the unused road sign Direction. Each 21-bit spec is exact in a float.
  internal bool Stacked=>Kind==Modular&&!NodePlacement&&Direction.x==-13;
  internal int SecondSign=>Stacked?(int)Direction.y:0;
  internal int ThirdSign=>Stacked?(int)Direction.z:0;
  internal ulong StackKey=>Stacked?(1UL<<42)|((ulong)(uint)SecondSign<<21)|(uint)ThirdSign:0;
  internal (int,float,float,float,float,ulong) SignKey=>(Symbol,T,Offset,SignAlong,SocketHeight,StackKey);
  internal bool ValidStack(){
   if(!Stacked)return true;
   int mount=ModularSignSpec.Mount(Symbol);
   return (mount==0||mount==2)&&!AutomaticSign&&StoredPanel(Symbol,mount)&&
    Direction.y==SecondSign&&Direction.z==ThirdSign&&(SecondSign!=0||ThirdSign==0)&&
    (SecondSign==0||StoredPanel(SecondSign,mount))&&(ThirdSign==0||StoredPanel(ThirdSign,mount));
  }
  static bool StoredPanel(int value,int mount)=>ModularSignSpec.Valid(value)&&ModularSignSpec.Normalize(value)==value&&
   (value&255)<ModularSignCatalog.Names.Length&&ModularSignSpec.Mount(value)==mount;
  public void Serialize<TWriter>(TWriter w) where TWriter:IWriter {
   bool extended=Kind==Modular&&(Stacked||AutomaticSign||SignAlong!=0);
   int version=Stacked?13:extended?12:Kind==ChevronGap?11:Kind==Modular?10:Kind==Chevron?9:
    Kind==BridgeJoint?8:Kind==7&&Symbol==7?7:6;
   w.Write(version);w.Write(Kind);w.Write(Symbol);w.Write(T);w.Write(Offset);w.Write(Height);
   w.Write(Width);w.Write(Reverse);w.Write(NodePlacement);
   // Road-mounted signs never need a node position. Reuse that slot so older
   // readers can discard an unknown version without shifting the next record.
   w.Write(extended?new float3(SignAlong,AutomaticSign?1:0,0):LocalPosition);
   w.Write(Direction);
  }
  public void Deserialize<TReader>(TReader r) where TReader:IReader {
   r.Read(out int v);r.Read(out Kind);r.Read(out Symbol);r.Read(out T);r.Read(out Offset);
   r.Read(out Height);r.Read(out Width);r.Read(out Reverse);
   AutomaticSign=false;SignAlong=0;NodePlacement=false;LocalPosition=Direction=default;
   if(v>=6){
    r.Read(out NodePlacement);r.Read(out LocalPosition);r.Read(out Direction);
    if(NodePlacement&&(!math.all(math.isfinite(LocalPosition))||!math.all(math.isfinite(Direction))||
       math.lengthsq(Direction)<.01f||Kind<1||Kind>6))Kind=0;
   }
   if(v==13&&(!Stacked||!math.all(math.isfinite(Direction))||!ValidStack()))Kind=0;
   if(v<13&&Kind==Modular)Direction.x=0;
   if(v==12||v==13){
    if(Kind!=Modular||!math.isfinite(LocalPosition.x)||math.abs(LocalPosition.x)>1024||
       (LocalPosition.y!=0&&LocalPosition.y!=1)||LocalPosition.z!=0)Kind=0;
    SignAlong=LocalPosition.x;AutomaticSign=LocalPosition.y==1;LocalPosition=default;
   }
   int maxKind=v==1?4:v==2?6:v==3?7:v==4?8:v>=11?ChevronGap:v>=10?Modular:v>=9?Chevron:v>=8?BridgeJoint:10;
   if(v<1||v>13||Kind<1||Kind>maxKind||!math.all(math.isfinite(new float4(T,Offset,Height,Width))))Kind=0;
   T=math.saturate(T);Width=math.clamp(Width,Kind==9?.3f:.5f,(Kind==1||IsTransverse(Kind))?128:12);
   if(Kind==Modular){
    Symbol=ModularSignSpec.Normalize(Symbol);
    if(!ModularSignSpec.Valid(Symbol)||(Symbol&255)>=ModularSignCatalog.Names.Length)Kind=0;
    return;
   }
   Symbol=math.clamp(Symbol,0,Kind==Chevron?7:Kind==BridgeJoint?0:Kind==8?1:Kind==5?38:
    Kind==6?RoadSignPolicy.TextValueCount-1:Kind==7?(v>=7?7:6):Kind==2?13:9);
  }
 }
}
