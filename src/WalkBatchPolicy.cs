namespace RoadStyleIntoKorea {
 internal static class WalkBatchPolicy {
  internal static bool Continue(bool loading,int completed,double milliseconds)=>completed==0||loading&&completed<8&&milliseconds<4;
 }
}
