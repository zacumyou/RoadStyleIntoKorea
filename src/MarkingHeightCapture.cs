using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
using Game.Net;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 void CaptureMarkingHeights(Entity owner){
  var ribbons=new List<RoadRibbon>(EdgeRoadRibbons(owner));
  if(EntityManager.HasComponent<Node>(owner)&&EntityManager.HasBuffer<ConnectedEdge>(owner))foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(owner,true))if(IsRoad(link.m_Edge))ribbons.AddRange(EdgeRoadRibbons(link.m_Edge));
  captureText.AppendLine($"HEIGHT_CONTEXT owner={owner} ribbons={ribbons.Count} bundleLift=0.025 nativeSamples=projection-input-not-final-rendered-pixels surface=RSIK-numeric-road-footprint");
  Action<string,float3> sample=(label,p)=>{
   float best=float.MaxValue,y=0;int picked=-1,hits=0;
   for(int i=0;i<ribbons.Count;i++)if(ribbons[i].Surface.TryHeight(p,out float h)){hits++;float d=math.abs(h-p.y);if(d<best){best=d;y=h;picked=i;}}
   captureText.AppendLine($"MARKING_HEIGHT {label} x={CaptureNumber(p.x)} y={CaptureNumber(p.y)} z={CaptureNumber(p.z)} surfaceFound={picked>=0} surfaceY={(picked>=0?CaptureNumber(y):"NA")} deltaY={(picked>=0?CaptureNumber(p.y-y):"NA")} ribbon={picked} candidates={hits}");
  };
  int lines=0;
  if(records.TryGetValue(owner,out var main))foreach(var bundle in new[]{main.EdgeBundle,main.JoinBundle})if(bundle!=null){
   foreach(var line in bundle.Lines){if(lines++>=64)break;
    captureText.AppendLine($"HEIGHT_BUNDLE line={lines} prefab={assets.Name(line.Prefab)} vertices={line.Points.Count} joins={bundle.Joins}");
    for(int j=0;j<5;j++){
     float t=j/4f;sample($"kind=bundle-input line={lines} t={t}",Geometry.Position(line.Curve,t));
     if(line.Points.Count>0){int i=(line.Points.Count-1)*j/4;sample($"kind=bundle-world-vertex line={lines} vertex={i}",line.Points[i]);}
    }
   }
   foreach(var surface in bundle.Visual.PavingSurfaces){var go=surface.Object;var mesh=surface.Mesh;
    captureText.AppendLine($"HEIGHT_BUNDLE_RENDER object={go!=null} mesh={mesh!=null} active={go!=null&&go.activeInHierarchy} lift={surface.Lift}");
    if(go==null||mesh==null)continue;var vertices=mesh.vertices;for(int j=0;j<5&&vertices.Length>0;j++){int i=(vertices.Length-1)*j/4;sample($"kind=uploaded-world-vertex vertex={i}",(float3)go.transform.TransformPoint(vertices[i]));}
   }
  }
  var seen=new HashSet<Entity>();int native=0;
  foreach(var map in new[]{records,approachRecords,approachStopRecords,manualRecords})if(map.TryGetValue(owner,out var record))foreach(var lane in record.Paint){
   if(native>=128||!Live(lane)||!EntityManager.HasComponent<Curve>(lane)||!seen.Add(lane))continue;native++;
   string name=assets.Name(Prefab(lane));captureText.AppendLine($"HEIGHT_NATIVE entity={lane} prefab={name}");
   CaptureComponent<Game.Net.Elevation>(lane);
   for(int j=0;j<5;j++)sample($"kind=native-projection-input entity={lane} t={j/4f}",Geometry.Position(CurveOf(lane),j/4f));
  }
  captureText.AppendLine($"HEIGHT_COMPLETE bundledVisited={lines} nativeVisited={native} limits=64-lines,128-native,5-samples");
 }
}}
