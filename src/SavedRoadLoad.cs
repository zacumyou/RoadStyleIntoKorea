namespace RoadStyleIntoKorea {
 internal static class SavedRoadLoad {
  internal static void Masks(bool curb,bool manual,bool approach,bool center,bool edge,bool crossing,
   bool paving,bool sideRoadBuffer,bool sideRoadSelected,bool nodeSideRoad,out int roadMask,out int nodeMask){
   int shared=(curb?128:0)|(center?1:0)|(edge?2:0)|(crossing?4:0)|(paving||sideRoadBuffer?8:0);
   roadMask=shared|(manual?64:0)|(approach?16:0)|(sideRoadSelected?(2|128):0);
   nodeMask=shared|(nodeSideRoad?8:0);
  }
 }
}
