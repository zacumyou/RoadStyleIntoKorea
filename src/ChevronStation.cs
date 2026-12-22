using Colossal.Serialization.Entities;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 // Stored separately to keep the v9 row and its deletion slots intact.
 public struct ChevronStation:IBufferElementData,ISerializable {
  public float Side,Fraction,Shift;
  public void Serialize<T>(T w) where T:IWriter {w.Write(Side);w.Write(Fraction);w.Write(Shift);}
  public void Deserialize<T>(T r) where T:IReader {r.Read(out Side);r.Read(out Fraction);r.Read(out Shift);}
 }
 public partial class StyleSystem {
  void StoreChevronShifts(Entity road,float side,float[] shifts){
   if(!EntityManager.HasBuffer<ChevronStation>(road)){
    if(shifts==null)return;
    EntityManager.AddBuffer<ChevronStation>(road);
   }
   var b=EntityManager.GetBuffer<ChevronStation>(road);
   for(int i=b.Length-1;i>=0;i--)if(b[i].Side==side)b.RemoveAt(i);
   if(shifts!=null)for(int i=0;i<shifts.Length;i++)
    b.Add(new ChevronStation{Side=side,Fraction=(i+.5f)/shifts.Length,Shift=shifts[i]});
  }
  float[] ReadChevronShifts(Entity road,ManualDecalChoice choice,int count){
   if(choice.Direction.y!=2||!EntityManager.HasBuffer<ChevronStation>(road))return null;
   var shifts=new float[count];
   foreach(var p in EntityManager.GetBuffer<ChevronStation>(road,true))
    if(p.Side==choice.Offset&&p.Fraction>=0&&p.Fraction<=1&&math.abs(p.Shift)<=16)
     shifts[ChevronPolicy.Slot(p.Fraction,count)]=p.Shift;
   return shifts;
  }
 }
}
