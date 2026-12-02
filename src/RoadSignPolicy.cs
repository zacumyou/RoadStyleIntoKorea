using System;
namespace RoadStyleIntoKorea {
 internal static class RoadSignPolicy {
  // Persisted IDs: append entries; never reorder these names.
  internal static readonly string[] Text={"BusOnly","Children","CityBridge","Entrance","Exit","Expressway","NoEntry","OneWay","ProtectionZone","Slow","UnprotectedTurn","HiPass","TollGate","Truck","Elderly","Airport","Disabled","ParkingLot"};
  // Legacy 0..32 = width group * 11 + index. New entries each own three stable IDs.
  internal static int TextIndex(int value)=>value<33?value%11:11+(value-33)/3;
  internal static int TextGroup(int value)=>value<33?value/11:(value-33)%3;
  internal static int TextValue(int index,int group)=>index<11?group*11+index:33+(index-11)*3+group;
  internal static int TextValueCount=>Text.Length*3;
  internal static int NextText(int value)=>TextValue((TextIndex(value)+1)%Text.Length,TextGroup(value));
  internal static int Kmh(float prefabSpeed)=>float.IsNaN(prefabSpeed)||float.IsInfinity(prefabSpeed)||prefabSpeed<=0?0:(int)Math.Round(prefabSpeed/2f);
  internal static int LaneKmh(float speed)=>float.IsNaN(speed)||float.IsInfinity(speed)||speed<=0||speed>400f/1.8f?0:(int)Math.Round(speed*1.8f);
  internal static int LaneSize(int group,float width)=>group==1?3:group==2?4:width>=3.5f?4:3;
  internal static string Asset(int kind,int symbol,float width,int kmh){
   if(symbol<0||kind==6&&symbol>=TextValueCount)return "";
   int group=kind==6?TextGroup(symbol):symbol/13,index=kind==6?TextIndex(symbol):symbol%13;
   if(group>2)return "";
   string token;
   if(kind==5){int speed=index==0?kmh:index*10;if(speed<10||speed>120||speed%10!=0)return "";token="Speed"+speed;}
   else if(kind==6)token=Text[index];else return "";
   return "CSKRRoadSign"+token+"Lane"+LaneSize(group,width)+"mDecal";
  }
 }
}
