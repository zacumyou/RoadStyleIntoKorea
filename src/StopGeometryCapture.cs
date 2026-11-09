using Game.Net;
using Game.Prefabs;
using Unity.Entities;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // On-demand only: distinguish native stop selection from a stale/render-only
 // pavement alias. Do not infer that a stop always requires a bay: road
 // prefabs (including Road Builder) decide which pieces satisfy these flags.
 void CaptureStopGeometry(Entity road){
  if(!IsRoad(road))return;
  captureText.AppendLine("STOP_GEOMETRY_BEGIN road="+road+" prefab="+assets.Name(Prefab(road)));
  CaptureComponent<Upgraded>(road);
  var prefab=Prefab(road);
  CaptureComponent<NetGeometryData>(prefab);
  if(EntityManager.HasBuffer<NetGeometryEdgeState>(prefab)){
   var states=EntityManager.GetBuffer<NetGeometryEdgeState>(prefab,true);
   for(int i=0;i<states.Length&&i<128;i++)captureText.AppendLine("STOP_EDGE_RULE index="+i+" "+CaptureFields.Fields(states[i]));
   if(states.Length>128)captureText.AppendLine("STOP_EDGE_RULE_TRUNCATED count="+states.Length);
  }
  if(EntityManager.HasBuffer<Game.Objects.SubObject>(road)){
   var objects=EntityManager.GetBuffer<Game.Objects.SubObject>(road,true);
   for(int i=0;i<objects.Length&&i<256;i++){
    var obj=objects[i].m_SubObject;if(!Live(obj))continue;var p=Prefab(obj);
    if(!EntityManager.HasComponent<NetObjectData>(p)&&!EntityManager.HasComponent<TransportStopData>(p))continue;
    captureText.AppendLine("STOP_SUBOBJECT entity="+obj+" prefab="+assets.Name(p)+" generatedPaint="+EntityManager.HasComponent<GeneratedPaint>(obj));
    CaptureComponent<Game.Objects.Attached>(obj);CaptureComponent<Game.Objects.Transform>(obj);
    CaptureComponent<NetObjectData>(p);CaptureComponent<PlaceableObjectData>(p);CaptureComponent<TransportStopData>(p);
   }
   if(objects.Length>256)captureText.AppendLine("STOP_SUBOBJECT_TRUNCATED count="+objects.Length);
  }
  if(EntityManager.HasComponent<Composition>(road)){
   var current=EntityManager.GetComponentData<Composition>(road);var original=OriginalPavingComposition(road,current);
   captureText.AppendLine("STOP_COMPOSITION current="+CaptureFields.Fields(current)+" original="+CaptureFields.Fields(original)+" nativePavingAlias="+nativePavingBindings.ContainsKey(road));
   CaptureStopMesh("current-edge",current.m_Edge);
   CaptureStopMesh("current-start",current.m_StartNode);CaptureStopMesh("current-end",current.m_EndNode);
   if(original.m_Edge!=current.m_Edge)CaptureStopMesh("original-edge",original.m_Edge);
   if(original.m_StartNode!=current.m_StartNode)CaptureStopMesh("original-start",original.m_StartNode);
   if(original.m_EndNode!=current.m_EndNode)CaptureStopMesh("original-end",original.m_EndNode);
  }
  captureText.AppendLine("STOP_GEOMETRY_END");
 }
 void CaptureStopMesh(string label,Entity cp){
  captureText.AppendLine("STOP_MESH label="+label+" composition="+cp);
  CaptureComponent<NetCompositionData>(cp);
  if(!EntityManager.HasComponent<NetCompositionMeshRef>(cp))return;
  var reference=EntityManager.GetComponentData<NetCompositionMeshRef>(cp);
  captureText.AppendLine("STOP_RENDER_REFERENCE "+CaptureFields.Fields(reference));
  CaptureComponent<NetCompositionMeshData>(reference.m_Mesh);
  if(!EntityManager.HasBuffer<NetCompositionPiece>(reference.m_Mesh))return;
  var pieces=EntityManager.GetBuffer<NetCompositionPiece>(reference.m_Mesh,true);
  for(int i=0;i<pieces.Length&&i<256;i++)captureText.AppendLine("STOP_RENDER_PIECE name="+PieceName(pieces[i].m_Piece)+" "+CaptureFields.Fields(pieces[i]));
  if(pieces.Length>256)captureText.AppendLine("STOP_RENDER_PIECE_TRUNCATED count="+pieces.Length);
 }
}}
