namespace RoadStyleIntoKorea {
 internal enum PaintTreeEdit { None, Add, Update }
 internal readonly struct PaintRegistrationCheck {
  internal readonly PaintTreeEdit Tree;
  internal readonly bool RepairRequired,CheckCulling;
  internal PaintRegistrationCheck(bool found,bool spatialMismatch,bool suppressed,bool hasCulling,bool hasBatch,bool updated){
   Tree=!found?PaintTreeEdit.Add:spatialMismatch?PaintTreeEdit.Update:PaintTreeEdit.None;
   RepairRequired=Tree!=PaintTreeEdit.None||suppressed||!hasCulling||!hasBatch;
   CheckCulling=!RepairRequired&&!updated;
  }
 }
}
