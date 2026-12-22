using System;
using System.Collections.Generic;
using Game;
using Game.Common;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {
 // Native area geometry must be submitted before the game's triangulation stage.
 public struct PolygonFillSurface:IComponentData {}
 public partial class FillSurfaceGeometrySystem:GameSystemBase {
  protected override void OnUpdate(){World.GetExistingSystemManaged<StyleSystem>()?.FinishFillSurfaceGeometry();}
 }
 public partial class FillSurfaceSystem:GameSystemBase {
  protected override void OnUpdate(){World.GetExistingSystemManaged<StyleSystem>()?.FlushFillSurfaces();}
 }
 public partial class EdgeMenuSystem {
  internal readonly SurfacePrefab[] FillPrefabs=new SurfacePrefab[3];
  EntityQuery fillAreaConfig;
  Texture2D yellowFillTexture;
  Material yellowFillMaterial;

  bool PrepareYellowFillMaterial(PrefabSystem ps){
   if(yellowFillMaterial!=null)return true;
   if(fillAreaConfig==default)fillAreaConfig=GetEntityQuery(ComponentType.ReadOnly<AreasConfigurationData>());
   if(fillAreaConfig.IsEmptyIgnoreFilter)return false;
   var template=ps.GetPrefab<AreasConfigurationPrefab>(fillAreaConfig.GetSingletonEntity())?.m_RenderedAreaMaterial;
   if(template==null)return false;
   // An opaque 8 x 128 texel crop of the installed centerline's BC7 sRGB atlas.
   // Let the GPU sample the same albedo as the NetLane, with a neutral tint.
   using(var stream=typeof(EdgeMenuSystem).Assembly.GetManifestResourceStream("RoadStyleIntoKorea.CenterYellowSolidFill.bc7"))
   using(var reader=new System.IO.BinaryReader(stream)){
    var bytes=reader.ReadBytes(1024);
    yellowFillTexture=new Texture2D(8,128,TextureFormat.BC7,false,false){
     name="RSIK centerline yellow",hideFlags=HideFlags.HideAndDontSave,
     wrapMode=TextureWrapMode.Mirror,filterMode=FilterMode.Bilinear};
    yellowFillTexture.LoadRawTextureData(bytes);yellowFillTexture.Apply(false,true);
   }
   yellowFillMaterial=new Material(template){name="RSIK centerline yellow fill",hideFlags=HideFlags.HideAndDontSave};
   yellowFillMaterial.SetTexture("_BaseColorMap",yellowFillTexture);
   return true;
  }
  protected override void OnDestroy(){
   if(yellowFillMaterial!=null)UnityEngine.Object.Destroy(yellowFillMaterial);
   if(yellowFillTexture!=null)UnityEngine.Object.Destroy(yellowFillTexture);
   base.OnDestroy();
  }

  void EnsureFillPrefabs(PrefabSystem ps){
   for(int i=0;i<3;i++){if(FillPrefabs[i]!=null)continue;
    if(i==1&&!PrepareYellowFillMaterial(ps))continue;
    var p=ScriptableObject.CreateInstance<SurfacePrefab>();p.name="RSIK Polygon Paint "+(i==0?"White":i==1?"Yellow":"BusBlue");
    var r=p.AddComponent<RenderedArea>();r.m_RendererPriority=10000;r.m_DecalLayerMask=Game.Rendering.DecalLayers.Roads;
    if(i==1){
     r.m_Material=yellowFillMaterial;r.m_Version=RenderedArea.Version.OverrideMaterial;r.m_BaseColor=Color.white;
    }else{
     var color=(i==0?Color.white:new Color(.12f,.47f,.85f))*.85f;color.a=1;r.m_BaseColor=color.linear;
    }
    r.m_Roundness=.01f;r.m_EdgeFadeRange=new float2(.75f,.25f);r.m_EdgeNormal=0;r.m_EdgeNoise=new float2(.5f,.5f);
    r.m_NormalOpacity=0;r.m_MetallicOpacity=0;r.m_Metallic=0;r.m_Smoothness=0;
    // Native AreasConfiguration material, not DefaultDecal or a custom volume.
    // No TerrainArea: the marking must never modify the terrain/road geometry.
    if(ps.AddPrefab(p))FillPrefabs[i]=p;else UnityEngine.Object.Destroy(p);
   }
  }
 }
 public partial class StyleSystem {
  int fillPreviewSurfaces;
  sealed class FillSurface {internal bool Preview;internal Entity Entity,Owner,Prefab;internal float3[] Points;internal bool Disposed;}
  readonly OwnerReferences<FillVisual> fillBoundaries=new OwnerReferences<FillVisual>();
  sealed class FillVisual {internal Entity Anchor;internal readonly HashSet<Entity> BoundaryOwners=new HashSet<Entity>();internal long Group;internal readonly Record Lines=new Record();internal readonly List<FillSurface> Areas=new List<FillSurface>();}
  readonly WorkQueue<FillSurface> fillSurfaceQueue=new WorkQueue<FillSurface>();
  internal void FlushFillSurfaces(){
   if(saving||fillSurfaceQueue.Count==0)return;int count=0;var watch=System.Diagnostics.Stopwatch.StartNew();
   while(fillSurfaceQueue.Count>0&&count++<32&&watch.Elapsed.TotalMilliseconds<2){var item=fillSurfaceQueue.Dequeue();if(item.Preview)fillPreviewSurfaces--;if(item.Disposed||!Live(item.Owner)||!EntityManager.Exists(item.Prefab))continue;
    if(!EntityManager.HasComponent<AreaData>(item.Prefab))continue;
    var entity=EntityManager.CreateEntity(EntityManager.GetComponentData<AreaData>(item.Prefab).m_Archetype);item.Entity=entity;
    EntityManager.SetComponentData(entity,new PrefabRef(item.Prefab));EntityManager.SetComponentData(entity,new Game.Areas.Area{m_Flags=Game.Areas.AreaFlags.Complete});
    // Lifetime is owned by FillVisual. Native Owner would register this transient paint
    // in road SubArea buffers, including references to visuals excluded from saves.
    EntityManager.AddComponent<GeneratedPaint>(entity);EntityManager.AddComponent<PolygonFillSurface>(entity);
    var nodes=EntityManager.GetBuffer<Game.Areas.Node>(entity);foreach(var p in item.Points)nodes.Add(new Game.Areas.Node{m_Position=p,m_Elevation=0});
   }
  }
  // Vanilla triangulates nodes inset by 0.10m. A 0.15m paint band vanishes.
  // Keep the native Area renderer/search/batching, but triangulate our transient
  // paint nodes exactly (without the terrain-area inset). Never touch user areas.
  EntityQuery fillGeometryQuery;
  internal void FinishFillSurfaceGeometry(){
   if(saving)return;
   if(fillGeometryQuery==default)fillGeometryQuery=GetEntityQuery(ComponentType.ReadOnly<PolygonFillSurface>(),ComponentType.ReadOnly<Updated>(),ComponentType.Exclude<Deleted>());
   var q=fillGeometryQuery;{
    if(q.IsEmptyIgnoreFilter)return;EntityManager.CompleteAllTrackedJobs();
    using(var all=q.ToEntityArray(Allocator.Temp))foreach(var e in all){
     var nodes=EntityManager.GetBuffer<Game.Areas.Node>(e,true);if(nodes.Length<3)continue;
     var triangles=EntityManager.GetBuffer<Game.Areas.Triangle>(e);triangles.Clear();
     var min=nodes[0].m_Position;var max=min;float3 center=0;
     var points=new NativeArray<float3>(nodes.Length,Allocator.Temp);try{
      for(int i=0;i<nodes.Length;i++){points[i]=nodes[i].m_Position;min=math.min(min,points[i]);max=math.max(max,points[i]);center+=points[i];}
      Game.Areas.GeometrySystem.Triangulate(points,triangles,default,0,Game.Areas.GeometrySystem.Area(nodes)>0);
     }finally{points.Dispose();}
     int lod=Game.Rendering.RenderingUtils.CalculateLodLimit(Game.Rendering.RenderingUtils.GetRenderingSize(math.max(max-min,new float3(.15f,1,.15f))),0);
     for(int i=0;i<triangles.Length;i++){var t=triangles[i];t.m_HeightRange=new Colossal.Mathematics.Bounds1(-.25f,.25f);t.m_MinLod=lod;triangles[i]=t;}
     var area=EntityManager.GetComponentData<Game.Areas.Area>(e);area.m_Flags=Game.Areas.AreaFlags.Complete;
     float signedArea=Game.Areas.GeometrySystem.Area(nodes);if(signedArea>0)area.m_Flags|=Game.Areas.AreaFlags.CounterClockwise;if(triangles.Length==0)area.m_Flags|=Game.Areas.AreaFlags.NoTriangles;EntityManager.SetComponentData(e,area);
     EntityManager.SetComponentData(e,new Game.Areas.Geometry{m_Bounds=new Colossal.Mathematics.Bounds3(min-new float3(0,.25f,0),max+new float3(0,.25f,0)),m_CenterPosition=center/nodes.Length,m_SurfaceArea=math.abs(signedArea)});
     if(triangles.Length==0)TestTrace.Event("ERROR","Polygon Surface exact triangulation empty "+e);
    }
   }
  }
  void TrackFillVisual(Entity anchor,FillVisual visual){
   visual.Anchor=anchor;
   foreach(var owner in visual.BoundaryOwners)fillBoundaries.Add(owner,visual);
  }
  void ReleaseFillVisual(FillVisual visual){if(visual==null)return;
   if(visual.Anchor!=Entity.Null){foreach(var owner in visual.BoundaryOwners)fillBoundaries.Remove(owner,visual);visual.Anchor=Entity.Null;}
   foreach(var e in visual.Lines.Paint)RetirePaint(e);visual.Lines.Paint.Clear();foreach(var s in visual.Areas){s.Disposed=true;if(EntityManager.Exists(s.Entity))RetirePaint(s.Entity);}visual.Areas.Clear();}
  void ReleaseFillVisuals(Record record){foreach(var v in record.Fills)ReleaseFillVisual(v);record.Fills.Clear();}
  IEnumerable<int> CreateFillSurface(Record record,FillRegion region,int mode,float spacing,bool mirror,float angle,float strokeWidth,int palette,Entity anchor=default){
   // All boundary owners, not only the anchor, can change between frame slices.
   using(var steps=CreateFillSurfaceCore(record,region,mode,spacing,mirror,angle,strokeWidth,palette,anchor).GetEnumerator()){
    while(FillRegionCurrent(region)){
     if(!steps.MoveNext())yield break;
     yield return steps.Current;
    }
    TestTrace.Event("FILL_BUILD_INVALIDATED","boundary changed between slices");
   }
  }
  IEnumerable<int> CreateFillSurfaceCore(Record record,FillRegion region,int mode,float spacing,bool mirror,float angle,float strokeWidth,int palette,Entity anchor){
   if(!FillRegionCurrent(region))yield break;
   var owners=new HashSet<Entity>();foreach(var e in region.Edges)owners.Add(e.Owner);var surface=ColorGuideRoadSurface(owners);yield return 0;
   var arcs=new List<Geometry.Arc>();foreach(var e in region.Edges)arcs.Add(new Geometry.Arc(e.Curve));
   float3 Point(float2 p){var world=region.Origin+new float3(p.x,0,p.y);if(region.ShoulderRails!=null)world.y=ShoulderHeight(region,world);
    if(surface!=null&&surface.TryHeight(world,out float y,region.ShoulderRails!=null ? .85f : 8)){world.y=y;return world;}
    if(region.ShoulderRails!=null)return world;
    float best=float.MaxValue;for(int i=0;i<arcs.Count;i++){var q=Geometry.Position(region.Edges[i].Curve,arcs[i].Nearest(world));float d=math.distancesq(q.xz,world.xz);if(d<best){best=d;world.y=q.y;}}return world;
   }
   if(!FillRegionCurrent(region))yield break;
   var visual=new FillVisual{Group=region.Edges[0].Fill};foreach(var boundaryOwner in owners)visual.BoundaryOwners.Add(boundaryOwner);record.Fills.Add(visual);if(anchor!=Entity.Null)TrackFillVisual(anchor,visual);var owner=region.Edges[0].Owner;
   try{
    var ps=World.GetExistingSystemManaged<PrefabSystem>();var prefab=World.GetExistingSystemManaged<EdgeMenuSystem>()?.FillPrefabs[palette];
    bool useNetLane=mode==1&&strokeWidth==PolygonFillGeometry.Width;
    if(ps==null||prefab==null||!ps.TryGetEntity(prefab,out var pe)||!EntityManager.HasComponent<AreaData>(pe)){if(!useNetLane){LineFillHint="RSIK.Fill.Unavailable";yield break;}pe=Entity.Null;}
    void AddSurface(List<float2> polygon){var points=new List<float3>();
     for(int i=0;i<polygon.Count;i++){var a=polygon[i];var b=polygon[(i+1)%polygon.Count];int n=math.max(1,(int)math.ceil(math.distance(a,b)/2));for(int j=0;j<n;j++)points.Add(Point(math.lerp(a,b,j/(float)n)));}
     var item=new FillSurface{Owner=owner,Prefab=pe,Points=points.ToArray(),Preview=ReferenceEquals(record,fillEditBuilding)};
     visual.Areas.Add(item);fillSurfaceQueue.Enqueue(item);if(item.Preview)fillPreviewSurfaces++;}
   if(useNetLane){
    var asset=palette==1?assets.Get(CenterLinePolicy.Asset((int)EdgeStyle.YellowSolid)):Entity.Null;
    if(asset==Entity.Null)asset=assets.Get(DrawnLinePolicy.Assets[palette==2?11:palette]);
    if(asset==Entity.Null)yield break;
    foreach(var contour in PolygonFillGeometry.Contours(region.Boundary,spacing))for(int i=0;i<contour.Count;i++){
     var patch=PolygonFillGeometry.CornerPatch(contour[(i+contour.Count-1)%contour.Count],contour[i],contour[(i+1)%contour.Count]);
     if(pe!=Entity.Null && patch!=null){AddSurface(patch);yield return 0;}
     foreach(var run in PolygonFillGeometry.ContourRuns(contour[i],contour[(i+1)%contour.Count],Point)){
      PaintDrawnLane(owner,visual.Lines,asset,Geometry.Line(run.Start,run.End));yield return 0;
     }
    }
   }else{
    var bands=region.Edges[0].KeepClear?PolygonFillGeometry.KeepPaint(region.Boundary):mode==2&&region.ShoulderRails!=null?ContinuousShoulderBands(region,spacing,mirror,angle,strokeWidth):PolygonFillGeometry.Bands(region.Boundary,mode,spacing,mirror,angle,strokeWidth);
    foreach(var polygon in bands){if(polygon.Count>=3)AddSurface(polygon);yield return 0;}
   }
   TestTrace.Event("POLYGON_FILL_SURFACE",$"mode={mode} nativeAreas={visual.Areas.Count} nativeLines={visual.Lines.Paint.Count}");
   }finally{if(!FillRegionCurrent(region)){ReleaseFillVisual(visual);record.Fills.Remove(visual);}}
  }
 }
}
