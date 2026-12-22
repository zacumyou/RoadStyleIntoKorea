using System;
using Game;
using Game.Common;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea
{
    public class EdgeToolPrefab:PrefabBase { public bool ParallelLane; public bool Eyedropper; public bool Crosswalk; public bool CrossingDistance; public bool DrawLine; public bool PolygonFill; public bool ColorGuide; public bool RedPaving; public bool Paving; public bool Curb; public bool Gutter; public bool SideRoad; public bool RemovePaint; public bool Diagnostic; public bool Center; public bool UTurn; public bool Guide; public bool GuideAuto; public bool Approach; public bool AddAll; public bool RemoveAll; public int ManualDecal; public int Divider; }
    public partial class EdgeStyleTool:ToolBaseSystem
    {
        PrefabBase prefab;
        bool CrosswalkMode=>(prefab as EdgeToolPrefab)?.Crosswalk==true;
        internal bool IsCrosswalkMode=>CrosswalkMode;
 internal bool IsEyedropperMode=>(prefab as EdgeToolPrefab)?.Eyedropper==true;
 internal bool IsRedPavingMode=>(prefab as EdgeToolPrefab)?.RedPaving==true;
 internal bool IsColorGuideMode=>(prefab as EdgeToolPrefab)?.ColorGuide==true;
 internal bool IsPolygonFillMode=>(prefab as EdgeToolPrefab)?.PolygonFill==true;
 internal bool IsDrawLineMode=>(prefab as EdgeToolPrefab)?.DrawLine==true;
 internal bool IsCrossingDistanceMode=>(prefab as EdgeToolPrefab)?.CrossingDistance==true;
        internal bool IsRemovePaintMode=>(prefab as EdgeToolPrefab)?.RemovePaint==true; internal bool IsGutterMode=>(prefab as EdgeToolPrefab)?.Gutter==true; internal bool IsCurbMode=>(prefab as EdgeToolPrefab)?.Curb==true;
        internal bool IsPavingMode=>(prefab as EdgeToolPrefab)?.Paving==true;
        internal bool IsSideRoadMode=>(prefab as EdgeToolPrefab)?.SideRoad==true;
        internal bool IsCenterMode=>(prefab as EdgeToolPrefab)?.Center==true;
        internal bool IsUTurnMode=>(prefab as EdgeToolPrefab)?.UTurn==true;
        internal bool IsGuideMode=>(prefab as EdgeToolPrefab)?.Guide==true;
        internal bool IsGuideAutoMode=>(prefab as EdgeToolPrefab)?.GuideAuto==true;
        internal int DividerGroup=>(prefab as EdgeToolPrefab)?.Divider??0;
        bool IsSolidDividerMode=>DividerGroup==3;
        readonly StyleSystem.DetailStroke detailStroke=new StyleSystem.DetailStroke();
        internal int ManualDecalKind=>(prefab as EdgeToolPrefab)?.ManualDecal??0;
        internal bool IsApproachMode=>(prefab as EdgeToolPrefab)?.Approach==true;
        internal bool IsLocalStylesMode=>(prefab as EdgeToolPrefab)?.AddAll==true||(prefab as EdgeToolPrefab)?.RemoveAll==true;
        void ExitOnReset(){if(secondaryApplyAction.WasPressedThisFrame()){World.GetExistingSystemManaged<StyleSystem>()?.PlayStyleSound(StyleSound.Cancel);Hover(Entity.Null);World.GetOrCreateSystemManaged<ToolSystem>().activeTool=World.GetOrCreateSystemManaged<DefaultToolSystem>();}}
        bool actionGuideAutoMode;
        bool actionGuideMode;
        bool actionUTurnMode;
        internal bool IsDiagnosticMode=>(prefab as EdgeToolPrefab)?.Diagnostic==true;
        bool actionDiagnosticMode;
        bool actionCrosswalkMode,actionPavingMode,actionCenterMode,actionSideRoadMode;
        Geometry.Arc hoverArc;
        Entity hovered;bool ownHighlight;
        void Hover(Entity edge)
        {
            if(edge==hovered)return;
            if(ownHighlight&&EntityManager.Exists(hovered))
            {
                EntityManager.RemoveComponent<Highlighted>(hovered);
                if(!EntityManager.HasComponent<BatchesUpdated>(hovered))EntityManager.AddComponent<BatchesUpdated>(hovered);
            }
            hovered=edge;ownHighlight=false;
            if(edge!=Entity.Null&&!EntityManager.HasComponent<Highlighted>(edge))
            {
                EntityManager.AddComponent<Highlighted>(edge);ownHighlight=true;
                if(!EntityManager.HasComponent<BatchesUpdated>(edge))EntityManager.AddComponent<BatchesUpdated>(edge);
            }
        }
        protected override void OnStopRunning(){detailStroke.Clear();if(IsPavingMode)World.GetExistingSystemManaged<StyleSystem>()?.ClearPavingHover();World.GetExistingSystemManaged<StyleSystem>()?.CloseFillContext();CancelParallelPlacement();if(IsEyedropperMode)World.GetExistingSystemManaged<StyleSystem>()?.ClearPresetSample();if(presetDragging)World.GetExistingSystemManaged<StyleSystem>()?.PresetCommand("clear","");presetDragging=false;CancelStyleDrag();World.GetExistingSystemManaged<StyleSystem>()?.EndGuideEdit();World.GetExistingSystemManaged<StyleSystem>()?.EndLineEdit();Hover(Entity.Null);base.OnStopRunning();}
        internal static Color BrushColor(EdgeStyle style,float alpha)=>style==EdgeStyle.WhiteSolid?new Color(177f/255,177f/255,176f/255,alpha):
            style>=EdgeStyle.YellowSolid?new Color(191f/255,150f/255,47f/255,alpha):new Color(.55f,.6f,.65f,alpha);
        internal static string BrushIcon(EdgeStyle style)=>"coui://rsik/Brush"+(style==EdgeStyle.WhiteSolid?"White":style>=EdgeStyle.YellowSolid?"Yellow":"None")+".svg";
        public override string toolID=>"RoadStyleIntoKorea.Edge";
        public override bool allowUnderground=>true;
        public override void ElevationDown()=>SetUnderground(true);
        public override void ElevationUp()=>SetUnderground(false);
        public override void ElevationScroll()=>SetUnderground(!requireUnderground);
        public override void SetUnderground(bool underground){if(requireUnderground==underground)return;ClearTrim();CancelParallelStroke();presetDragging=false;CancelStyleDrag();Hover(Entity.Null);requireUnderground=underground;detailStroke.Clear();}
        public override PrefabBase GetPrefab()=>prefab;
        public override bool TrySetPrefab(PrefabBase p){if(!(p is EdgeToolPrefab))return false;if(prefab!=p){detailStroke.Clear();if(IsPavingMode)World.GetExistingSystemManaged<StyleSystem>()?.ClearPavingHover();CancelParallelPlacement();if(IsEyedropperMode)World.GetExistingSystemManaged<StyleSystem>()?.ClearPresetSample();presetDragging=false;CancelStyleDrag();World.GetExistingSystemManaged<StyleSystem>()?.EndGuideEdit();World.GetExistingSystemManaged<StyleSystem>()?.EndLineEdit();}prefab=p;return true;}
        public override void InitializeRaycast(){base.InitializeRaycast();m_ToolRaycastSystem.typeMask=TypeMask.Net;m_ToolRaycastSystem.netLayerMask=Game.Net.Layer.Road;m_ToolRaycastSystem.collisionMask=requireUnderground?CollisionMask.Underground:CollisionMask.OnGround|CollisionMask.Overground;m_ToolRaycastSystem.raycastFlags|=RaycastFlags.SubElements;
            if(SocketPlacementMode()){
                m_ToolRaycastSystem.typeMask|=TypeMask.StaticObjects;
                if(!requireUnderground)m_ToolRaycastSystem.typeMask|=TypeMask.Terrain;
            }
            if(IsParallelLaneMode){m_ToolRaycastSystem.typeMask|=TypeMask.StaticObjects;m_ToolRaycastSystem.raycastFlags|=RaycastFlags.EditorContainers|RaycastFlags.UpgradeIsMain;if(!requireUnderground||World.GetExistingSystemManaged<StyleSystem>()?.ParallelConnect==true)m_ToolRaycastSystem.typeMask|=TypeMask.Terrain;m_ToolRaycastSystem.netLayerMask|=Game.Net.Layer.LaneEditor;m_ToolRaycastSystem.raycastFlags|=RaycastFlags.Markers;}if(IsColorGuideMode){m_ToolRaycastSystem.raycastFlags|=RaycastFlags.Markers;m_ToolRaycastSystem.netLayerMask|=Game.Net.Layer.PublicTransportRoad;}}
        Game.Input.IProxyAction NativeAction(string name)
        {
            var property=typeof(Game.Input.InputManager).GetProperty("toolActionCollection",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var collection=property?.GetValue(Game.Input.InputManager.instance) as Game.Input.UIInputActionCollection;
            if(collection==null){return null;}
            foreach(var alias in collection.m_InputActions)if(alias.aliasName==name)return alias.GetState(GetType().Name,(source,action,mask,transform)=>new Game.Input.DisplayNameOverride(source,action,IsSideRoadMode?(name=="Upgrade Net Edge"?"RSIK Add side road":"RSIK Remove side road"):IsUTurnMode?(name=="Upgrade Net Edge"?"RSIK Add U-turn zone":"RSIK Remove U-turn zone"):IsDiagnosticMode?"RSIK Capture network":IsCenterMode?(name=="Upgrade Net Edge"?"RSIK Apply center":"RSIK Reset center"):IsPavingMode?ToolText.PavingAction(name=="Upgrade Net Edge"):ToolText.Action(CrosswalkMode,name=="Upgrade Net Edge"),alias.displayPriority,Game.Input.InputManager.DeviceType.None,transform));
            return null;
        }
        internal void CycleSelection(bool reverse=false){
         if(IsPolygonFillMode){World.GetExistingSystemManaged<StyleSystem>()?.FillContextCommand(reverse?"previous":"next");return;}
         if(IsEyedropperMode||IsParallelLaneMode||IsSolidDividerMode)return;
         var symbols=World.GetExistingSystemManaged<StyleSystem>();
         if(symbols?.SignSearchFocused==true||ManualDecalKind==ManualDecalChoice.BridgeJoint)return;
         if(StyleSystem.IsSymbolKind(ManualDecalKind)&&symbols!=null){symbols.SelectSymbol((symbols.SymbolBrush(ManualDecalKind)+(reverse?StyleSystem.SymbolCount-1:1))%StyleSystem.SymbolCount);return;}
         int count=ManualDecalKind==ManualDecalChoice.Chevron?ChevronPolicy.BrushCount:IsCenterMode?5:IsDrawLineMode?DrawnLinePolicy.LineCount:IsColorGuideMode?DrawnLinePolicy.ColorCount:IsDiagnosticMode?3:IsPavingMode?PavingPolicy.StyleCount:IsSideRoadMode?10:ManualDecalKind==2?StyleSystem.ManualArrowSymbols.Length:ManualDecalKind==5?13:ManualDecalKind==6?RoadSignPolicy.Text.Length:DividerGroup==1?3:DividerGroup==2?5:IsRedPavingMode||IsGutterMode||ManualDecalKind==8?2:4;
         for(int i=0;i<(reverse?count-1:1);i++)CycleSelectionForward();
         World.GetExistingSystemManaged<StyleSystem>()?.PlayStyleSound(StyleSound.Select);
        }
        void CycleSelectionForward(){var system=World.GetExistingSystemManaged<StyleSystem>();if(system==null)return;if(IsRedPavingMode)system.CycleRedPaving();else if(IsColorGuideMode)system.CycleColorGuideBrush();else if(IsDrawLineMode)system.CycleLineBrush();else if(IsCrossingDistanceMode)return;else if(IsSideRoadMode)system.AdjustSideRoadWidth(1,true);else if(DividerGroup>0)system.CycleDivider(DividerGroup);else if(IsGutterMode)system.CycleGutterBrush();else if(ManualDecalKind==ManualDecalChoice.Chevron)system.ChevronBrush=ChevronPolicy.Next(system.ChevronBrush);else if(ManualDecalKind==8)system.CycleHump();else if((ManualDecalKind==5||ManualDecalKind==6)&&!system.SignSearchFocused)system.CycleRoadSign(ManualDecalKind);else if(ManualDecalKind==2)system.CycleManualArrow();else if(ManualDecalKind>0||IsRemovePaintMode||IsCurbMode||IsGuideMode||IsGuideAutoMode||IsUTurnMode||IsApproachMode||IsLocalStylesMode||IsSideRoadMode){}else if(IsDiagnosticMode)system.CycleCaptureScope();else if(IsCenterMode)system.CycleCenterBrush();else if(IsPavingMode)system.CyclePavingBrush();else if(CrosswalkMode)system.CycleCrosswalkBrush();else system.CycleEdgeBrush();}
        void RefreshActions(){actionDiagnosticMode=IsDiagnosticMode;actionGuideAutoMode=IsGuideAutoMode;actionGuideMode=IsGuideMode;actionUTurnMode=IsUTurnMode;actionCenterMode=IsCenterMode;actionCrosswalkMode=CrosswalkMode;actionPavingMode=IsPavingMode;actionSideRoadMode=IsSideRoadMode;applyActionOverride=NativeAction("Upgrade Net Edge");secondaryApplyActionOverride=NativeAction("Downgrade Net Edge");applyAction.shouldBeEnabled=true;secondaryApplyAction.shouldBeEnabled=true;cancelAction.shouldBeEnabled=false;}
        protected override void OnStartRunning(){base.OnStartRunning();RefreshActions();}
        JobHandle UpdateWithoutSound(JobHandle deps)
        {
            if(ManualDecalKind!=ManualDecalChoice.Modular)return ProcessToolInput(deps);
            var advice=World.GetExistingSystemManaged<StyleSystem>()?.SignAdvice;
            try{return ProcessToolInput(deps);}
            finally{advice?.EndFrame();}
        }
        JobHandle ProcessToolInput(JobHandle deps)
        {
            applyMode=ApplyMode.None;
            if(IsPolygonFillMode){deps.Complete();var fillOverlay=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var fillBuffer=fillOverlay.GetBuffer(out var fillWriter);fillWriter.Complete();World.GetExistingSystemManaged<StyleSystem>()?.DrawFocusedFill(fillBuffer);fillOverlay.AddBufferWriter(default);}
            var contextSystem=World.GetExistingSystemManaged<StyleSystem>();var contextKeys=UnityEngine.InputSystem.Keyboard.current;
            if(ManualDecalKind==ManualDecalChoice.Modular&&contextSystem?.EditingSign==true){
                deps.Complete();
                var focus=Game.Input.InputManager.instance;
                bool keys=Application.isFocused&&!focus.hasInputFieldFocus&&!focus.overlayActive&&!contextSystem.MenuSearchFocused&&!contextSystem.SignSearchFocused&&contextKeys!=null;
                if(keys&&contextKeys.escapeKey.wasPressedThisFrame){contextSystem.SignAction(7);return deps;}
                var renderer=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();
                var editBuffer=renderer.GetBuffer(out var writer);writer.Complete();
                contextSystem.UpdateSignEdit(editBuffer,keys&&(contextKeys.enterKey.wasPressedThisFrame||contextKeys.numpadEnterKey.wasPressedThisFrame));
                renderer.AddBufferWriter(default);return deps;
            }
            if(IsPolygonFillMode&&contextSystem?.FillContextOpen==true&&Application.isFocused&&!Game.Input.InputManager.instance.hasInputFieldFocus&&contextKeys!=null){
             if(contextKeys.escapeKey.wasPressedThisFrame){contextSystem.FillContextCommand("close");return deps;}
             if((contextKeys.leftShiftKey.isPressed||contextKeys.rightShiftKey.isPressed)&&(contextKeys.rKey.wasPressedThisFrame||contextKeys.tKey.wasPressedThisFrame)){contextSystem.FillContextCommand(contextKeys.tKey.wasPressedThisFrame?"previous":"next");return deps;}
            }
            var uiInput=Game.Input.InputManager.instance;
            if(World.GetExistingSystemManaged<StyleSystem>()?.MenuSearchFocused==true||!Application.isFocused||!uiInput.controlOverWorld||uiInput.hasInputFieldFocus||uiInput.overlayActive){
                deps.Complete();contextSystem?.CancelShoulderStroke();CancelParallelStroke();if(IsParallelLaneMode)World.GetExistingSystemManaged<StyleSystem>()?.ResetParallelHover();if(presetDragging)World.GetExistingSystemManaged<StyleSystem>()?.PresetCommand("clear","");presetDragging=false;CancelStyleDrag();World.GetExistingSystemManaged<StyleSystem>()?.CancelLineDrag();Hover(Entity.Null);return deps;
            }
            deps.Complete();var system=World.GetExistingSystemManaged<StyleSystem>();if(system!=null)system.ToolResetHandled=false;
            if(detailStroke.Last!=Entity.Null){
                var pointer=UnityEngine.InputSystem.Mouse.current;var controls=Game.Input.InputManager.instance;
                if(pointer==null||!pointer.leftButton.isPressed||pointer.rightButton.isPressed||!Application.isFocused||!controls.controlOverWorld||controls.hasInputFieldFocus||controls.overlayActive)detailStroke.Clear();
            }
            if(system!=null&&IsPavingMode)system.PavingHint="RSIK.Paving.NoTarget";
            if(actionDiagnosticMode!=IsDiagnosticMode||actionGuideAutoMode!=IsGuideAutoMode||actionGuideMode!=IsGuideMode||actionUTurnMode!=IsUTurnMode||actionCenterMode!=IsCenterMode||actionCrosswalkMode!=CrosswalkMode||actionPavingMode!=IsPavingMode||actionSideRoadMode!=IsSideRoadMode)RefreshActions();
            if(system!=null&&(applyAction.WasPressedThisFrame()||secondaryApplyAction.WasPressedThisFrame()))system.PrioritizeUserEdit();
            var keyboard=UnityEngine.InputSystem.Keyboard.current;
            if(system!=null&&Application.isFocused&&!Game.Input.InputManager.instance.hasInputFieldFocus&&keyboard!=null&&(keyboard.rKey.wasPressedThisFrame||keyboard.tKey.wasPressedThisFrame)&&(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed)){CycleSelection(keyboard.tKey.wasPressedThisFrame);}
            if(IsDrawLineMode&&system?.MovingStroke==true&&keyboard?.escapeKey.wasPressedThisFrame==true){system.CancelLineDrag();return deps;}
            if(system!=null&&IsPolygonFillMode&&keyboard?.escapeKey.wasPressedThisFrame==true){system.CancelShoulderStroke();system.CloseFillContext();}
            if(system!=null&&IsSideRoadMode&&Application.isFocused&&!Game.Input.InputManager.instance.hasInputFieldFocus&&keyboard!=null){
             if(keyboard.numpadPlusKey.wasPressedThisFrame||keyboard.equalsKey.wasPressedThisFrame)system.AdjustSideRoadWidth(1);
             if(keyboard.numpadMinusKey.wasPressedThisFrame||keyboard.minusKey.wasPressedThisFrame)system.AdjustSideRoadWidth(-1);
            }
            int zoneDelta=0;
            if(system!=null&&IsUTurnMode&&Application.isFocused&&!Game.Input.InputManager.instance.hasInputFieldFocus&&keyboard!=null){
             if(keyboard.numpadPlusKey.wasPressedThisFrame||keyboard.equalsKey.wasPressedThisFrame)zoneDelta++;
             if(keyboard.numpadMinusKey.wasPressedThisFrame||keyboard.minusKey.wasPressedThisFrame)zoneDelta--;
            }
            if(system!=null&&IsEyedropperMode){UpdateEyedropper(system);return deps;}
            if(system!=null&&IsSolidDividerMode){UpdateSolidDividerTool(system,keyboard);return deps;}
            if(system!=null&&UpdateStyleDrag(system))return deps;
            if(system==null||!StyleRaycast(system,out Entity owner,out RaycastHit hit,out var socket)){if(IsPolygonFillMode){
                 system?.ClearFillHover();
                 var mouseState=UnityEngine.InputSystem.Mouse.current;
                 if(mouseState?.rightButton.wasPressedThisFrame==true)system?.CancelShoulderStroke();
                 else if(mouseState?.leftButton.wasReleasedThisFrame==true)system?.FinishShoulderStroke();
                 else if(mouseState?.leftButton.isPressed!=true)system?.CancelShoulderStroke();
                }if(IsParallelLaneMode){
                system?.ResetParallelHover();
                if(parallelDragging&&system!=null){
                 var strokeOverlay=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();
                 var strokeBuffer=strokeOverlay.GetBuffer(out var writer);writer.Complete();
                 ParallelStroke(system,Entity.Null,null,strokeBuffer,lastParallelScale,lastParallelPointer);
                 strokeOverlay.AddBufferWriter(default);return deps;
                }
            }if(zoneDelta!=0)system?.AdjustUTurnLength(Entity.Null,zoneDelta);system?.CancelLineDrag();if(IsRedPavingMode&&UnityEngine.InputSystem.Mouse.current?.leftButton.wasPressedThisFrame==true)system?.CancelRedPavingClick();Hover(Entity.Null);if(IsPolygonFillMode&&system?.FillEditing==true){if(UnityEngine.InputSystem.Mouse.current?.rightButton.wasPressedThisFrame==true)system.FillEditCommand("cancel");}else ExitOnReset();return deps;}
            if(socket.Host!=Entity.Null&&socket.Road==Entity.Null){
                Hover(Entity.Null);
                var mouse=UnityEngine.InputSystem.Mouse.current;
                if(secondaryApplyAction.WasPressedThisFrame()||mouse!=null&&mouse.rightButton.wasPressedThisFrame){
                    ExitOnReset();return deps;
                }
                var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();
                var draw=render.GetBuffer(out var writer);writer.Complete();
                bool place=applyAction.WasPressedThisFrame()||mouse!=null&&mouse.leftButton.wasPressedThisFrame;
                try{system.IndependentSignTool(socket,draw,place);}
                finally{render.AddBufferWriter(default);}
                return deps;
            }
            if(IsParallelLaneMode){
                var placed=parallelMarkerOnly?Entity.Null:ParallelHit(hit.m_HitEntity,owner);
                var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();
                var draw=render.GetBuffer(out var writer);writer.Complete();
                Hover(Entity.Null);
                float3 pointer=validParallelRay?ParallelHoverGeometry.PointerAtHeight(parallelPointerRay,hit.m_HitPosition):hit.m_HitPosition;
                float scale=ParallelPixelScale(pointer);
                if(system.ParallelConnect){
                 system.ResetParallelHover();ParallelConnectTool(system,placed,pointer,draw,scale,system.LineTarget(hit.m_HitEntity,owner));render.AddBufferWriter(default);return deps;
                }
                parallelConnectStart=Entity.Null;
                if(placed!=Entity.Null&&!parallelDragging){
                 system.ResetParallelHover();system.ParallelStatus="RSIK.Parallel.Remove";DrawPlacedParallel(placed,draw,scale);
                 render.AddBufferWriter(default);
                 if(applyAction.WasPressedThisFrame())EditInstalled(system,placed);
                 else if(!system.ParallelEdit&&!TrimKey()&&secondaryApplyAction.WasPressedThisFrame())BeginParallelRemoval(placed);
                 return deps;
                }
                var target=system.LineTarget(hit.m_HitEntity,owner);
                bool terrain=!requireUnderground&&EntityManager.HasComponent<Game.Common.Terrain>(owner);
                var layers=terrain?CollisionMask.OnGround:requireUnderground?CollisionMask.Underground:CollisionMask.OnGround|CollisionMask.Overground;
                var paths=ParallelDragMoved()?system.ParallelPreview(ref target,pointer,scale,terrain||parallelMarkerOnly,layers,draw,dragGuide):null;
                ParallelStroke(system,target,paths,draw,scale,pointer);
                render.AddBufferWriter(default);
                ExitOnReset();return deps;
            }
            if(IsDrawLineMode||IsPolygonFillMode||IsColorGuideMode||IsRedPavingMode){
 Hover(Entity.Null);var target=system.LineTarget(hit.m_HitEntity,owner,IsColorGuideMode);
 var lineOverlay=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var lineBuffer=lineOverlay.GetBuffer(out var lineWriter);lineWriter.Complete();
 var mouse=UnityEngine.InputSystem.Mouse.current;
 if(mouse!=null&&IsRedPavingMode)system.RedPavingTool(target,hit.m_HitPosition,lineBuffer,mouse.leftButton.wasPressedThisFrame,mouse.rightButton.wasPressedThisFrame,keyboard!=null&&(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed));
 else if(mouse!=null&&IsPolygonFillMode){
  var pointer=hit.m_HitPosition;
  var camera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.activeCamera;
  if(camera!=null&&!system.FillManualMode)pointer=ParallelHoverGeometry.PointerAtHeight(ToolRaycastSystem.CalculateRaycastLine(camera),pointer);
  system.FillTool(target,pointer,lineBuffer,mouse.leftButton.wasPressedThisFrame,mouse.rightButton.wasPressedThisFrame,mouse.leftButton.isPressed);
 }
 else if(mouse!=null)system.DrawLineTool(target,hit.m_HitPosition,lineBuffer,mouse.leftButton.wasPressedThisFrame,mouse.leftButton.isPressed,mouse.leftButton.wasReleasedThisFrame,mouse.rightButton.wasPressedThisFrame,IsColorGuideMode,IsDrawLineMode&&Application.isFocused&&!Game.Input.InputManager.instance.hasInputFieldFocus&&keyboard!=null&&(keyboard.leftCtrlKey.isPressed||keyboard.rightCtrlKey.isPressed));
 lineOverlay.AddBufferWriter(default);return deps;
 }
 if(!IsDiagnosticMode&&(system.InvisibleStyleEdge(hit.m_HitEntity)||system.InvisibleStyleEdge(owner))){Hover(Entity.Null);ExitOnReset();return deps;}
 if(IsCrossingDistanceMode){
 var target=system.CrossingDistanceTarget(hit.m_HitEntity,hit.m_HitPosition);
 if(target==Entity.Null)target=system.CrossingDistanceTarget(owner,hit.m_HitPosition);
 Hover(Entity.Null);system.CrossingDistanceHover=target;
 if(target!=Entity.Null){var distanceOverlay=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var distanceBuffer=distanceOverlay.GetBuffer(out var writer);writer.Complete();system.DrawCrossingDistanceTarget(target,distanceBuffer);distanceOverlay.AddBufferWriter(default);}
 var mouse=UnityEngine.InputSystem.Mouse.current;
 if(target!=Entity.Null&&mouse!=null&&mouse.leftButton.wasPressedThisFrame)system.AdjustCrossingDistance(target,keyboard!=null&&(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed)?-1:1);
 ExitOnReset();return deps;
 }
 if(IsRemovePaintMode){var target=system.LineTarget(hit.m_HitEntity,owner);if(target==Entity.Null)target=owner;
 var paintCamera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.activeCamera;
 if(paintCamera!=null)hit.m_HitPosition=ParallelHoverGeometry.PointerAtHeight(ToolRaycastSystem.CalculateRaycastLine(paintCamera),hit.m_HitPosition);
 Hover(Entity.Null);var removeOverlay=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var removeBuffer=removeOverlay.GetBuffer(out var writer);writer.Complete();bool handled=system.RemovePaintTool(target,hit.m_HitPosition,removeBuffer,applyAction.WasPressedThisFrame(),secondaryApplyAction.WasPressedThisFrame());removeOverlay.AddBufferWriter(default);if(secondaryApplyAction.WasPressedThisFrame()&&!handled)ExitOnReset();return deps;} if(IsLocalStylesMode){
                var target=hit.m_HitEntity;if(!system.LocalStyleTarget(target))target=owner;
                if(!system.LocalStyleTarget(target)){Hover(Entity.Null);ExitOnReset();return deps;}
                Hover(target);
                if(secondaryApplyAction.WasPressedThisFrame()){ExitOnReset();return deps;}
                if(applyAction.WasPressedThisFrame())system.ChooseLocalStyles(target,(prefab as EdgeToolPrefab).RemoveAll);
                return deps;
            }
            if(IsGuideMode||IsGuideAutoMode){
                Hover(Entity.Null);var target=hit.m_HitEntity;if(!system.IsRoad(target)&&!EntityManager.HasComponent<Game.Net.Node>(target))target=owner;
                var guideOverlay=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var guideBuffer=guideOverlay.GetBuffer(out var job);job.Complete();if(IsGuideAutoMode)system.GuideAutoTool(target,hit.m_HitPosition,guideBuffer,applyAction.WasPressedThisFrame(),secondaryApplyAction.WasPressedThisFrame());else system.GuideTool(target,hit.m_HitPosition,guideBuffer,applyAction.WasPressedThisFrame(),secondaryApplyAction.WasPressedThisFrame());guideOverlay.AddBufferWriter(default);if(!system.ToolResetHandled)ExitOnReset();return deps;}
            if(IsDiagnosticMode)
            {
                if(secondaryApplyAction.WasPressedThisFrame()){ExitOnReset();return deps;}
                Entity target=hit.m_HitEntity;
                if(!system.IsRoad(target)&&!EntityManager.HasComponent<Game.Net.Node>(target))target=owner;
                if(!system.IsRoad(target)&&!EntityManager.HasComponent<Game.Net.Node>(target)){Hover(Entity.Null);ExitOnReset();return deps;}
                Hover(target);
                if(applyAction.WasPressedThisFrame())system.CaptureNetwork(target,hit.m_HitPosition);
                return deps;
            }
            if(ManualDecalKind>=1&&ManualDecalKind<=6){
 var node=EntityManager.HasComponent<Game.Net.Node>(hit.m_HitEntity)?hit.m_HitEntity:owner;
 if(EntityManager.HasComponent<Game.Net.Node>(node)){
  Hover(Entity.Null);var input=Game.Input.InputManager.instance;if(!Application.isFocused||!input.controlOverWorld||input.hasInputFieldFocus||input.overlayActive||system.SignSearchFocused)return deps;
  var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var job);job.Complete();var mouse=UnityEngine.InputSystem.Mouse.current;
  bool reset=mouse!=null&&mouse.rightButton.wasPressedThisFrame;bool place=mouse!=null&&mouse.leftButton.wasPressedThisFrame;
  bool handled=ManualDecalKind==1?system.NodeStopTool(node,hit.m_HitPosition,draw,place,reset,keyboard!=null&&(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed)):system.NodeManualTool(node,hit.m_HitPosition,ManualDecalKind,draw,place,reset,keyboard!=null&&(keyboard.leftAltKey.isPressed||keyboard.rightAltKey.isPressed));render.AddBufferWriter(default);if(reset&&!handled)ExitOnReset();return deps;
 }
}
if(IsSideRoadMode){
 var sideCamera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.activeCamera;
 if(sideCamera!=null)hit.m_HitPosition=ParallelHoverGeometry.PointerAtHeight(ToolRaycastSystem.CalculateRaycastLine(sideCamera),hit.m_HitPosition);
 var node=EntityManager.HasComponent<Game.Net.Node>(hit.m_HitEntity)?hit.m_HitEntity:owner;
 if(EntityManager.HasComponent<Game.Net.Node>(node)){
  Hover(Entity.Null);var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var writer);writer.Complete();var mouse=UnityEngine.InputSystem.Mouse.current;
  bool apply=mouse!=null&&mouse.leftButton.wasPressedThisFrame,reset=mouse!=null&&mouse.rightButton.wasPressedThisFrame;
  if(apply||reset)system.PrioritizeUserEdit();bool handled=system.NodeSideRoadTool(node,hit.m_HitPosition,draw,apply,reset);
  if(!handled&&EntityManager.HasBuffer<Game.Net.ConnectedEdge>(node)){
   foreach(var link in EntityManager.GetBuffer<Game.Net.ConnectedEdge>(node,true)){
    if(system.SideRoadTool(link.m_Edge,hit.m_HitPosition,draw,apply,reset)){handled=true;break;}
   }
  }
  render.AddBufferWriter(default);if(reset&&!handled)ExitOnReset();return deps;
 }
}
var edge=hit.m_HitEntity;if(!system.IsRoad(edge))edge=owner;
            bool? crosswalkArrows=CrosswalkMode&&keyboard!=null?PedestrianArrowPolicy.ClickOverride(
                keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed,
                keyboard.leftAltKey.isPressed||keyboard.rightAltKey.isPressed):null;
            if(CrosswalkMode&&keyboard!=null&&(keyboard.leftCtrlKey.isPressed||keyboard.rightCtrlKey.isPressed)){
                var input=Game.Input.InputManager.instance;
                if(!Application.isFocused||!input.controlOverWorld||input.hasInputFieldFocus||input.overlayActive){Hover(Entity.Null);return deps;}
                var target=hit.m_HitEntity;if(!system.IsRoad(target)&&!EntityManager.HasComponent<Game.Net.Node>(target))target=owner;
                var node=system.CrosswalkJunction(target,hit.m_HitPosition);Hover(node);
                if(node==Entity.Null){ExitOnReset();return deps;}
                var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var job);job.Complete();
                var mouse=UnityEngine.InputSystem.Mouse.current;bool click=mouse!=null&&mouse.leftButton.wasPressedThisFrame;
                system.JunctionCrosswalkTool(node,draw,click,crosswalkArrows);render.AddBufferWriter(default);ExitOnReset();return deps;
            }
            bool modular=ManualDecalKind==ManualDecalChoice.Modular;
            bool freeSign=modular&&keyboard!=null&&(keyboard.leftCtrlKey.isPressed||keyboard.rightCtrlKey.isPressed);
            if(modular&&socket.Host==Entity.Null){
                var camera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.activeCamera;
                if(camera!=null)hit.m_HitPosition=ParallelHoverGeometry.PointerAtHeight(ToolRaycastSystem.CalculateRaycastLine(camera),hit.m_HitPosition);
                if(EntityManager.HasComponent<Game.Net.Node>(hit.m_HitEntity)||!system.IsRoad(edge))
                    edge=system.SignNodeRoad(EntityManager.HasComponent<Game.Net.Node>(hit.m_HitEntity)?hit.m_HitEntity:owner,hit.m_HitPosition);
                if(ModularSignSpec.Mount(system.ModularSelection)==1)edge=system.SocketApproach(edge,hit.m_HitPosition);
                else if(camera!=null&&system.ModularReplaceMount)
                    hit.m_HitPosition=system.PickInstalledSign(edge,ToolRaycastSystem.CalculateRaycastLine(camera),hit.m_HitPosition);
            }
            bool detailMode=ManualDecalKind==9||ManualDecalKind==10;
            if(detailMode&&system.IsRoad(edge)&&EntityManager.HasComponent<Game.Net.Curve>(edge)&&EntityManager.HasComponent<Game.Net.EdgeGeometry>(edge)&&!EntityManager.HasComponent<Game.Net.Node>(hit.m_HitEntity)&&system.PickPaving(edge,hit.m_HitPosition)==null){
                var ends=EntityManager.GetComponentData<Game.Net.Edge>(edge);
                var path=EntityManager.GetComponentData<Game.Net.Curve>(edge).m_Bezier;
                var node=Unity.Mathematics.math.distancesq(path.a,hit.m_HitPosition)<Unity.Mathematics.math.distancesq(path.d,hit.m_HitPosition)?ends.m_Start:ends.m_End;
                if(system.ResolveNodeSurfaceTarget(node,hit.m_HitPosition,3,out var adjacent,out var projected)){edge=adjacent;hit.m_HitPosition=projected;}
            }
            if((IsPavingMode||IsCurbMode||IsGutterMode||detailMode)&&(EntityManager.HasComponent<Game.Net.Node>(hit.m_HitEntity)||!system.IsRoad(edge))){
                var node=EntityManager.HasComponent<Game.Net.Node>(hit.m_HitEntity)?hit.m_HitEntity:owner;
                if(system.ResolveNodeSurfaceTarget(node,hit.m_HitPosition,detailMode?3:IsGutterMode?2:IsCurbMode?1:0,out var nearest,out var surfaceHit)){edge=nearest;hit.m_HitPosition=surfaceHit;}
            }
            Entity pickedCrosswalk=Entity.Null;bool crosswalkStart=false;
            if(CrosswalkMode){
                var camera=World.GetExistingSystemManaged<Game.Rendering.CameraUpdateSystem>()?.activeCamera;
                if(camera!=null)hit.m_HitPosition=ParallelHoverGeometry.PointerAtHeight(ToolRaycastSystem.CalculateRaycastLine(camera),hit.m_HitPosition);
                var crossTarget=hit.m_HitEntity;
                if(!system.IsRoad(crossTarget)&&!EntityManager.HasComponent<Game.Net.Node>(crossTarget))crossTarget=owner;
                if(!system.ResolveCrosswalkTarget(crossTarget,hit.m_HitPosition,out edge,out pickedCrosswalk,out crosswalkStart)){Hover(Entity.Null);ExitOnReset();return deps;}
            }
            if(!system.IsRoad(edge)||!EntityManager.HasComponent<Game.Net.Curve>(edge)){if(zoneDelta!=0)system.AdjustUTurnLength(Entity.Null,zoneDelta);Hover(Entity.Null);ExitOnReset();return deps;}
            system.PrepareToolTarget(edge);
            if(IsSideRoadMode){
                Hover(Entity.Null);
                // The native Upgrade Net Edge action can reject clicks on a road's
                // sidewalk subelement. The raycast and world-input guards above
                // already establish a valid target for this visual-only tool.
                var mouse=UnityEngine.InputSystem.Mouse.current;
                bool apply=applyAction.WasPressedThisFrame()||mouse!=null&&mouse.leftButton.wasPressedThisFrame;
                bool reset=secondaryApplyAction.WasPressedThisFrame()||mouse!=null&&mouse.rightButton.wasPressedThisFrame;
                if(apply||reset)system.PrioritizeUserEdit();
                var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var job);job.Complete();
                bool handled=system.NodeSideRoadTool(edge,hit.m_HitPosition,draw,apply,reset);
                if(!handled)handled=system.SideRoadTool(edge,hit.m_HitPosition,draw,apply,reset);
                render.AddBufferWriter(default);
                if(reset&&!handled)ExitOnReset();return deps;
            }
            if(detailMode){
                Hover(Entity.Null);var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var job);job.Complete();
                var mouse=UnityEngine.InputSystem.Mouse.current;bool apply=applyAction.WasPressedThisFrame()||mouse!=null&&mouse.leftButton.wasPressedThisFrame;
                bool reset=secondaryApplyAction.WasPressedThisFrame()||mouse!=null&&mouse.rightButton.wasPressedThisFrame;
                if(apply||reset)detailStroke.Clear();
                system.SidewalkDetailTool(edge,hit.m_HitPosition,ManualDecalKind,draw,apply,reset,detailStroke);render.AddBufferWriter(default);return deps;
            }
            if(IsCurbMode||IsGutterMode){Hover(Entity.Null);var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var job);job.Complete();
                bool handled=IsGutterMode?system.GutterTool(edge,hit.m_HitPosition,draw,applyAction.WasPressedThisFrame(),secondaryApplyAction.WasPressedThisFrame()):system.CurbTool(edge,hit.m_HitPosition,draw,applyAction.WasPressedThisFrame(),secondaryApplyAction.WasPressedThisFrame());render.AddBufferWriter(default);if(secondaryApplyAction.WasPressedThisFrame()&&!handled)ExitOnReset();return deps;}
            if(DividerGroup>0){Hover(Entity.Null);var input=Game.Input.InputManager.instance;if(!input.controlOverWorld||input.hasInputFieldFocus)return deps;var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var job);job.Complete();system.DividerTool(edge,hit.m_HitPosition,DividerGroup,draw,applyAction.WasPressedThisFrame(),secondaryApplyAction.WasPressedThisFrame());render.AddBufferWriter(default);return deps;}
            if(ManualDecalKind>0){
                if(system.SignSearchFocused||!Game.Input.InputManager.instance.controlOverWorld||Game.Input.InputManager.instance.hasInputFieldFocus){Hover(Entity.Null);return deps;}
                Hover(Entity.Null);var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var job);job.Complete();
                bool shift=keyboard!=null&&(keyboard.leftShiftKey.isPressed||keyboard.rightShiftKey.isPressed);
                var input=Game.Input.InputManager.instance;var mouse=UnityEngine.InputSystem.Mouse.current;
                // The native upgrade alias excludes Shift. Only accept the fallback over a valid world hit.
                bool reverseShared=keyboard!=null&&(keyboard.leftAltKey.isPressed||keyboard.rightAltKey.isPressed);
                bool place=applyAction.WasPressedThisFrame()||((shift||reverseShared||modular||ManualDecalKind==6)&&Application.isFocused&&input.controlOverWorld&&!input.hasInputFieldFocus&&!input.overlayActive&&mouse!=null&&mouse.leftButton.wasPressedThisFrame);
                if(place)system.PrioritizeUserEdit();
                bool reset=secondaryApplyAction.WasPressedThisFrame()||modular&&mouse!=null&&mouse.rightButton.wasPressedThisFrame;
                bool handled=system.ManualDecalTool(edge,hit.m_HitPosition,ManualDecalKind,draw,place,reset,shift,reverseShared,freeSign,socket);render.AddBufferWriter(default);
                if(secondaryApplyAction.WasPressedThisFrame()&&!handled)ExitOnReset();return deps;
            }
            if(secondaryApplyAction.WasPressedThisFrame()){
                bool affected=IsApproachMode?EntityManager.HasComponent<ApproachChoice>(edge)&&EntityManager.GetComponentData<ApproachChoice>(edge).Enabled:IsUTurnMode?EntityManager.HasComponent<UTurnChoice>(edge):IsCenterMode?EntityManager.HasComponent<CenterChoice>(edge)&&(EntityManager.GetComponentData<CenterChoice>(edge).Left!=0||EntityManager.GetComponentData<CenterChoice>(edge).Right!=0):IsPavingMode?EntityManager.HasBuffer<PavingChoice>(edge)&&EntityManager.GetBuffer<PavingChoice>(edge,true).Length>0:CrosswalkMode?EntityManager.HasComponent<CrosswalkChoice>(edge)&&(EntityManager.GetComponentData<CrosswalkChoice>(edge).Start!=0||EntityManager.GetComponentData<CrosswalkChoice>(edge).End!=0):EntityManager.HasComponent<EdgeChoice>(edge)&&(EntityManager.GetComponentData<EdgeChoice>(edge).Left!=0||EntityManager.GetComponentData<EdgeChoice>(edge).Right!=0);
                if(!affected){ExitOnReset();return deps;}
            }
            if(IsApproachMode){
                Hover(edge);
                if(applyAction.WasPressedThisFrame())system.QueueApproach(edge,false);
                else if(secondaryApplyAction.WasPressedThisFrame())system.QueueApproach(edge,true);
                return deps;
            }
            if(IsUTurnMode){
                if(zoneDelta!=0)system.AdjustUTurnLength(edge,zoneDelta);
                Hover(Entity.Null);var render=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var draw=render.GetBuffer(out var job);job.Complete();system.UTurnTool(edge,hit.m_HitPosition,draw,applyAction.WasPressedThisFrame(),secondaryApplyAction.WasPressedThisFrame());render.AddBufferWriter(default);return deps;}
            if(IsCenterMode)
            {
                Hover(Entity.Null);var centerOverlay=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();
                var centerBuffer=centerOverlay.GetBuffer(out var centerDeps);centerDeps.Complete();
                float selected=system.DrawCenterPreview(edge,hit.m_HitPosition,centerBuffer);
                centerOverlay.AddBufferWriter(default);
                if(applyAction.WasPressedThisFrame())system.ChooseCenter(edge,selected,false);
                else if(secondaryApplyAction.WasPressedThisFrame()){system.ChooseCenter(edge,selected,true);if(!system.ToolResetHandled)ExitOnReset();}
                return deps;
            }
            if(IsPavingMode)
            {
                Hover(Entity.Null);
                var region=system.PickPaving(edge,hit.m_HitPosition);
                if(region==null){ExitOnReset();return deps;}
                if(region!=null)
                {
                    system.DrawPavingHover(edge,region);
                    if(applyAction.WasPressedThisFrame())system.ChoosePaving(edge,region,false,true);
                    else if(secondaryApplyAction.WasPressedThisFrame()){system.ChoosePaving(edge,region,true);if(!system.ToolResetHandled)ExitOnReset();}
                }
                return deps;
            }
            Hover(Entity.Null);
            var c=EntityManager.GetComponentData<Game.Net.Curve>(edge).m_Bezier;if(hoverArc==null||!Geometry.SameCurve(hoverArc.Curve,c))hoverArc=new Geometry.Arc(c);float t=hoverArc.Nearest(hit.m_HitPosition);
            var position=Geometry.Position(c,t);bool left=math.dot(hit.m_HitPosition-position,Geometry.Left(Geometry.Tangent(c,t)))>=0;if(!CrosswalkMode)left=system.RoadBoundarySide(edge,hit.m_HitPosition,left);
            var overlay=World.GetOrCreateSystemManaged<Game.Rendering.OverlayRenderSystem>();var buffer=overlay.GetBuffer(out var drawDeps);drawDeps.Complete();
            bool enabled=Mod.Options!=null&&Mod.Options.Enabled;
            system.DrawMarkingPreview(edge,hit.m_HitPosition,CrosswalkMode,left,buffer,
                enabled?(CrosswalkMode?new Color(.1f,.85f,1,.65f):BrushColor(Mod.Options.Brush,.65f)):new Color(1,.2f,.2f,.65f),pickedCrosswalk,crosswalkStart);
            if(!CrosswalkMode)buffer.DrawCircle(BrushColor(Mod.Options.Brush,.95f),hit.m_HitPosition+new float3(0,.03f,0),.45f);
            overlay.AddBufferWriter(default);
            var crossMouse=UnityEngine.InputSystem.Mouse.current;
            var worldInput=Game.Input.InputManager.instance;
            bool crossPointer=CrosswalkMode&&Application.isFocused&&worldInput.controlOverWorld&&
                !worldInput.overlayActive&&!worldInput.hasInputFieldFocus&&crossMouse!=null;
            if(CrosswalkMode&&!crossPointer)return deps;
            bool crossApply=applyAction.WasPressedThisFrame()||crossPointer&&crossMouse.leftButton.wasPressedThisFrame;
            if(crossApply){if(CrosswalkMode)system.ApplyCrosswalkTarget(edge,pickedCrosswalk,crosswalkStart,false,crosswalkArrows);else system.ChooseEdge(edge,left,false);}
            else if(secondaryApplyAction.WasPressedThisFrame()||crossPointer&&crossMouse.rightButton.wasPressedThisFrame){if(CrosswalkMode)system.ApplyCrosswalkTarget(edge,pickedCrosswalk,crosswalkStart,true,null);else system.ChooseEdge(edge,left,true);if(!system.ToolResetHandled)ExitOnReset();}
            return deps;
        }
    }
    public partial class EdgeMenuSystem:GameSystemBase {
        static readonly string[] ToolNames={"ParallelLane","Eyedropper","RedPaving","ColorGuide","DrawLine","PolygonFill","CrossingDistance","RoadEdge","Center","Crosswalk","Paving","Curb","Gutter","SideRoad","SpeedHump","ModularSigns","ChevronSigns","BridgeJoint","Tactile","CyclePath","UTurn","Guide","GuideAuto","Approach","ManualStop","ManualArrow","ManualUTurn","ManualDiamond","ManualSpeed","ManualText","MergeDivider","BusDivider","SolidDivider","AddAll","RemoveAll","RemovePaint","Diagnostic"};
        internal readonly System.Collections.Generic.Dictionary<string,EdgeToolPrefab> Tools=new System.Collections.Generic.Dictionary<string,EdgeToolPrefab>();
        protected override void OnUpdate(){using(TestTrace.Measure("EdgeStyleTool.OnUpdate")){
            
            var ps=World.GetExistingSystemManaged<PrefabSystem>();if(ps==null)return;EnsureFillPrefabs(ps);if(Tools.Count==ToolNames.Length)return;
            string location=typeof(Mod).Assembly.Location;
            if(Game.SceneFlow.GameManager.instance.modManager.TryGetExecutableAsset(typeof(Mod).Assembly,out var asset))location=asset.path;
            Game.SceneFlow.GameManager.instance.userInterface.view.uiSystem.AddHostLocation("rsik",System.IO.Path.GetDirectoryName(location),false);
            foreach(var name in ToolNames){
                if(Tools.ContainsKey(name))continue;
                var p=ScriptableObject.CreateInstance<EdgeToolPrefab>();p.name="RSIK"+name+"Tool";
                p.ParallelLane=name=="ParallelLane";p.Eyedropper=name=="Eyedropper";p.RedPaving=name=="RedPaving";p.ColorGuide=name=="ColorGuide";p.DrawLine=name=="DrawLine";p.PolygonFill=name=="PolygonFill";p.CrossingDistance=name=="CrossingDistance";p.Divider=name=="MergeDivider"?1:name=="BusDivider"?2:name=="SolidDivider"?3:0;
                p.ManualDecal=name=="ModularSigns"?ManualDecalChoice.Modular:name=="ChevronSigns"?ManualDecalChoice.Chevron:name=="BridgeJoint"?ManualDecalChoice.BridgeJoint:name=="Tactile"?9:name=="CyclePath"?10:name=="SpeedHump"?8:name=="ManualStop"?1:name=="ManualArrow"?2:name=="ManualUTurn"?3:name=="ManualDiamond"?4:name=="ManualSpeed"?5:name=="ManualText"?6:0; p.AddAll=name=="AddAll";p.RemoveAll=name=="RemoveAll";p.RemovePaint=name=="RemovePaint";p.Approach=name=="Approach";p.GuideAuto=name=="GuideAuto";p.Guide=name=="Guide";p.Center=name=="Center";p.Crosswalk=name=="Crosswalk";p.Paving=name=="Paving";p.Curb=name=="Curb";p.Gutter=name=="Gutter";p.SideRoad=name=="SideRoad";p.UTurn=name=="UTurn";p.Diagnostic=name=="Diagnostic";
                var ui=p.AddComponent<UIObject>();ui.m_Icon="coui://rsik/"+(name=="Center"?"CenterLine":name)+".svg";
                // No maintenance group: tools are activated from our GameTopRight menu.
                if(ps.AddPrefab(p))Tools.Add(name,p);else UnityEngine.Object.Destroy(p);
            }
        }}
    }
}
