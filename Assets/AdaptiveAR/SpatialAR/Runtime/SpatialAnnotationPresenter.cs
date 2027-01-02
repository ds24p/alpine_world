using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AdaptiveAR.Spatial
{
    [DefaultExecutionOrder(50)]
    public sealed class SpatialAnnotationPresenter : MonoBehaviour
    {
        public JunctionContextDetector context;
        public SpatialAnnotationPlacement placement;
        public Camera viewer;
        public RouteDetailCard details;
        public InformationDensityController density;
        public DestinationNavigation navigation;
        public Material lineMaterial;
        public Color accent=new Color(.5f,.86f,.81f,.9f);
        [Range(.05f,.6f)] public float opacity=.24f;
        public float nominalWorldWidth=2.2f; // Retained serialized compatibility; text/projection sizing owns the footprint.
        public float minimumPixelWidth=90,maximumPixelWidth=190,maximumPixelHeight=54;
        public float targetTextPixels=16,maximumViewportWidthFraction=.24f,scaleResponse=18;
        public float maximumVisibilityDistance=45,minimumVisibilityDistance=2.5f;
        public float maximumLayoutLift=.55f,yawDegreesPerSecond=360;
        public float maximumDensityPixelHeight=104,maximumDensityLayoutOffset=1;
        public bool terrainOcclusion=true;
        public IReadOnlyList<SpatialRouteLabel> Labels=>pool;
        public int CreatedLabelCount {get;private set;}
        readonly List<SpatialRouteLabel> pool=new List<SpatialRouteLabel>();
        readonly List<SpatialRouteLabel> arranged=new List<SpatialRouteLabel>(8);
        readonly Vector3[] corners=new Vector3[4];
        readonly RaycastHit[] hits=new RaycastHit[16];
        static readonly float[] panelSamples = { .15f, .5f, .85f };
        static readonly Vector2[] layoutOffsets = {
            Vector2.zero, Vector2.up, Vector2.left, Vector2.right,
            Vector2.up + Vector2.left, Vector2.up + Vector2.right, Vector2.up * 2f, Vector2.down
        };
        readonly List<Rect> placedPanels = new List<Rect>(8);
        readonly List<Rect> projectedSigns = new List<Rect>(12);
        public bool OverlapsProjectedSign(Rect rect) => projectedSigns.Any(sign => sign.Overlaps(rect));
        Transform worldRoot;

        public bool IsEssential(SpatialRouteLabel label) =>
            !navigation || label.data.edgeId == navigation.RecommendedEdgeId;

        void OnDensityChanged(DensityCategory category, int previous, int next)
        {
            if (category == DensityCategory.Trail) RefreshContent();
        }


        void OnEnable(){context.Entered+=Enter;context.Exited+=Leave;if(density)density.CategoryChanged+=OnDensityChanged;if(navigation)navigation.RouteChanged+=RefreshContent;if(context.Current!=null)Enter();}
        void OnDisable(){if(context){context.Entered-=Enter;context.Exited-=Leave;}if(density)density.CategoryChanged-=OnDensityChanged;if(navigation)navigation.RouteChanged-=RefreshContent;Leave();}
        public void RefreshContent(){if(context.Current==null)return;foreach(var v in pool)if(v.root.activeSelf){var source=context.Current.branches.Find(b=>b.edgeId==v.data.edgeId);if(source!=null)v.data=navigation?navigation.Describe(source):source;SetContent(v);}}
        void Enter()
        {
            if(!worldRoot){worldRoot=new GameObject("World anchored route annotations").transform;worldRoot.SetParent(transform,false);}
            var routes=context.Outgoing().Where(branch => !navigation ||
                navigation.Router.edges.TryGetValue(branch.edgeId, out var edge) && edge.usable).ToList();
            for(int i=0;i<routes.Count;i++)
            {
                if(i==pool.Count)pool.Add(Create());
                var v=pool[i];v.data=navigation?navigation.Describe(routes[i]):routes[i];v.root.name="AR branch — "+v.data.edgeId;
                v.anchor=placement.Position(v.data,out v.surface,out v.tangent,out v.resolved);
                v.root.transform.position=v.anchor;v.layoutOffset=Vector3.zero;v.poseInitialized=false;
                v.placementSlot = 0;
                v.lastOccluded = float.NegativeInfinity;
                v.usingRequiredOverlay = false;
                v.worldPlacementClearSince = float.PositiveInfinity;
                SetContent(v);v.root.SetActive(true);v.SetTarget(false,opacity);
            }
            for(int i=routes.Count;i<pool.Count;i++)pool[i].root.SetActive(false);
        }
        void SetContent(SpatialRouteLabel v)
        {
            // Preserve full route names. A bounded two-line heading is measured before sizing the card.
            int level=density?density.AppliedDensity:2;bool recommended=navigation&&v.data.edgeId==navigation.RecommendedEdgeId;
            string branchName=context.Current?.branches.Find(b=>b.edgeId==v.data.edgeId)?.title??v.data.title;
            string text=density?DensityContentRules.Primary(level,recommended,navigation.DestinationName,"Via "+branchName):v.data.title;
            v.title.text=text;
            const float canvasWidth=450;
            var settings=v.title.GetGenerationSettings(new Vector2(350,0));
            float titleHeight=Mathf.Max(54,v.title.cachedTextGeneratorForLayout.GetPreferredHeight(text,settings)+8);
            string secondary=density?DensityContentRules.Secondary(level,v.data,level>=3&&navigation&&!v.data.requiresReview?navigation.EstimatedMovingTime(v.data.distanceMeters):null):"";v.secondary.text=secondary;v.secondary.gameObject.SetActive(secondary.Length>0);
            var secondarySettings=v.secondary.GetGenerationSettings(new Vector2(canvasWidth-32,0));
            float secondaryHeight=secondary.Length==0?0:v.secondary.cachedTextGeneratorForLayout.GetPreferredHeight(secondary,secondarySettings)+8;
            v.panel.sizeDelta=new Vector2(canvasWidth,titleHeight+secondaryHeight+48);
            v.title.rectTransform.anchoredPosition=new Vector2(32,v.panel.sizeDelta.y*.5f-12-titleHeight*.5f);
            v.secondary.rectTransform.sizeDelta=new Vector2(canvasWidth-32,secondaryHeight);v.secondary.rectTransform.anchoredPosition=new Vector2(0,v.panel.sizeDelta.y*.5f-16-titleHeight-secondaryHeight*.5f);
            v.title.rectTransform.sizeDelta=new Vector2(350,titleHeight);
            v.bearing.GetComponent<RectTransform>().anchoredPosition=new Vector2(-canvasWidth*.5f+34,v.title.rectTransform.anchoredPosition.y);
            v.hint.rectTransform.anchoredPosition=new Vector2(0,-v.panel.sizeDelta.y*.5f+14);
            v.hint.rectTransform.sizeDelta=new Vector2(canvasWidth-28,22);
        }
        SpatialRouteLabel Create()
        {
            var v=new SpatialRouteLabel();v.root=new GameObject("Spatial route label");v.root.transform.SetParent(worldRoot,false);
            v.panel=MinimalARWidgets.Panel("Billboard label",v.root.transform,new Vector2(420,86),MinimalARWidgets.TrailSurface(opacity),out v.background);
            v.group=v.panel.gameObject.AddComponent<CanvasGroup>();
            var icon=MinimalARWidgets.Rect("Directional bearing glyph",v.panel,new Vector2(52,52),new Vector2(-180,9));
            icon.localScale=Vector3.one*1.35f;
            v.bearing=icon.gameObject.AddComponent<DirectionArrowGraphic>();v.bearing.color=accent;
            v.title=MinimalARWidgets.Text("Destination",v.panel,new Vector2(330,54),new Vector2(30,10),42,new Color(.96f,.99f,.98f));
            v.secondary=MinimalARWidgets.Text("Density-specific route details",v.panel,new Vector2(390,120),new Vector2(0,-10),30,new Color(.91f,.96f,.95f));
            var shadow=v.title.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(.015f,.03f,.035f,.7f);shadow.effectDistance=new Vector2(1,-1.2f);
            v.hint=MinimalARWidgets.Text("Target hint",v.panel,new Vector2(390,22),new Vector2(0,-29),24,accent,TextAnchor.MiddleRight);
            MinimalARWidgets.ApplyAnnotationOverlay(v.panel);
            v.arrow=Line("Actual outgoing trail direction",v.root.transform,.026f);
            v.leader=Line("Anchor leader",v.root.transform,.008f);v.leader.enabled=false;
            CreatedLabelCount++;return v;
        }
        LineRenderer Line(string name,Transform parent,float width)
        {
            var r=new GameObject(name).AddComponent<LineRenderer>();r.transform.SetParent(parent,false);
            r.sharedMaterial=MinimalARWidgets.AnnotationOverlay ? MinimalARWidgets.AnnotationOverlay : lineMaterial;r.useWorldSpace=true;r.widthMultiplier=width;r.numCapVertices=2;r.numCornerVertices=2;
            r.startColor=r.endColor=accent;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return r;
        }
        void Leave(){foreach(var v in pool)if(v.root)v.root.SetActive(false);if(details)details.Close();}
        void LateUpdate()
        {
            if (navigation && navigation.Completed)
            {
                foreach (var label in pool)
                    if (label.root && label.root.activeSelf) label.root.SetActive(false);
                return;
            }
            if(!viewer||context.Current==null)return;
            arranged.Clear();
            foreach(var v in pool)
            {
                if(!v.root.activeSelf)continue;
                Vector3 viewport=viewer.WorldToViewportPoint(v.anchor);float distance=Vector3.Distance(viewer.transform.position,v.anchor);
                bool visible=!(navigation&&navigation.OffTrail)&&viewport.z>0&&viewport.x>.015f&&viewport.x<.985f&&viewport.y>.015f&&viewport.y<.985f&&distance>=minimumVisibilityDistance&&distance<=maximumVisibilityDistance;
                v.suppressionReason=distance<minimumVisibilityDistance||distance>maximumVisibilityDistance?"Distance":"OutsideView";
                if(visible&&terrainOcclusion)
                {
                    visible = !TerrainOccludes(v.anchor, .12f, placement.surfaceMask);
                    if (!visible) v.suppressionReason = "Occluded";
                    if (!visible) v.lastOccluded = Time.unscaledTime;
                    else if (Time.unscaledTime - v.lastOccluded < .12f)
                    {
                        v.suppressionReason = "Occluded";
                        visible = false;
                    }
                }
                v.eligible=visible;
                if (!visible)
                {
                    Hide(v, v.suppressionReason);
                    continue;
                }
                v.group.alpha=details&&details.IsOpen ? .22f : 1f;
                var tint=v.background.color;tint.a=Mathf.Max(.72f,tint.a);v.background.color=tint;
                Vector3 basePosition=v.anchor+Vector3.up*.18f;
                Vector3 flat=Vector3.ProjectOnPlane(basePosition-viewer.transform.position,Vector3.up);
                Quaternion yaw=viewer.transform.rotation;
                v.panel.rotation=v.poseInitialized?Quaternion.RotateTowards(v.panel.rotation,yaw,yawDegreesPerSecond*Time.unscaledDeltaTime):yaw;
                v.panel.position=basePosition;
                FitProjection(v);
                v.desiredLayoutOffset=Vector3.zero;arranged.Add(v);
            }
            // Required cues reserve screen space before supplementary branches.
            arranged.Sort((a, b) =>
            {
                int priority = IsEssential(b).CompareTo(IsEssential(a));
                return priority != 0 ? priority : string.CompareOrdinal(a.data.edgeId, b.data.edgeId);
            });
            placedPanels.Clear();
            RefreshProjectedSigns();
            if (density && density.presentation) density.presentation.RefreshTrailCorridors();
            int optionalRendered = 0;
            int optionalBudget = density ? density.BudgetFor(DensityCategory.Trail) : int.MaxValue;
            foreach (var label in arranged)
            {
                bool essential = IsEssential(label);
                if (!essential && optionalRendered >= optionalBudget)
                {
                    Hide(label, "Capacity");
                    continue;
                }

                bool placed = TryPlace(label);
                if (!placed && !essential)
                {
                    Hide(label, label.suppressionReason);
                    continue;
                }

                if (essential && !placed)
                {
                    label.usingRequiredOverlay = true;
                    label.worldPlacementClearSince = float.PositiveInfinity;
                    if (!PlaceRequiredOverlay(label))
                    {
                        Hide(label, label.suppressionReason);
                        continue;
                    }
                }
                else if (essential && label.usingRequiredOverlay)
                {
                    float now = Time.unscaledTime;
                    if (float.IsPositiveInfinity(label.worldPlacementClearSince)) label.worldPlacementClearSince = now;
                    if (now - label.worldPlacementClearSince < .20f)
                    {
                        Vector3 worldPosition = label.panel.position, worldScale = label.panel.localScale;
                        Quaternion worldRotation = label.panel.rotation;
                        if (!PlaceRequiredOverlay(label))
                        {
                            label.panel.SetPositionAndRotation(worldPosition, worldRotation);
                            label.panel.localScale = worldScale;
                            label.usingRequiredOverlay = false;
                        }
                    }
                    else label.usingRequiredOverlay = false;
                }
                else label.usingRequiredOverlay = false;
                placedPanels.Add(ScreenRect(label.panel));
                label.visible = true;
                label.panel.gameObject.SetActive(true);
                label.arrow.enabled = true;
                if (!essential) optionalRendered++;
                Vector3 displacement = label.panel.position - label.anchor;
                label.leader.enabled = displacement.sqrMagnitude > .08f;
                if (label.leader.enabled)
                {
                    label.leader.enabled = true;
                    label.leader.positionCount = 2;
                    label.leader.SetPosition(0, label.anchor);
                    label.leader.SetPosition(1, label.panel.position);
                }
                DrawArrow(label, Vector3.Distance(viewer.transform.position, label.anchor));
                label.poseInitialized = true;
            }
        }

        bool TryPlace(SpatialRouteLabel label)
        {
            Vector3 origin = label.anchor + Vector3.up * .18f;
            float lift = density && density.AppliedDensity >= 3 ? maximumDensityLayoutOffset : maximumLayoutLift;
            label.suppressionReason = "Overlap";
            for (int attempt = -1; attempt < layoutOffsets.Length; attempt++)
            {
                if (attempt == label.placementSlot) continue;
                int slot = attempt < 0 ? label.placementSlot : attempt;
                var offset = layoutOffsets[slot];
                label.panel.position = origin + (viewer.transform.right * offset.x + Vector3.up * offset.y) * lift;
                ClampProjection(label);
                Rect bounds = ScreenRect(label.panel);
                if (!FitsScreen(bounds) || placedPanels.Any(r => r.Overlaps(bounds))) continue;
                if (OverlapsProjectedSign(bounds)) { label.suppressionReason = "Occluded"; continue; }
                if (density && density.presentation && (density.presentation.OverlapsProtectedPanel(bounds) ||
                    density.presentation.ProjectedTrailCorridors.Any(r => r.Overlaps(bounds)))) continue;
                if (terrainOcclusion && PanelOccluded(label.panel, placement.surfaceMask))
                {
                    label.suppressionReason = "Occluded";
                    continue;
                }
                label.layoutOffset = label.panel.position - origin;
                label.placementSlot = slot;
                return true;
            }
            return false;
        }

        bool PlaceRequiredOverlay(SpatialRouteLabel label)
        {
            // Reserve a camera-facing cue if the world-space panel cannot clear a board.
            Vector3 screen = viewer.WorldToViewportPoint(label.anchor);
            label.panel.rotation = viewer.transform.rotation;
            float x = Mathf.Clamp(screen.x, .14f, .86f);
            float y = Mathf.Clamp(screen.y + .12f, .12f, .88f);
            foreach (var offset in layoutOffsets)
                if (TryOverlayPosition(label, x + offset.x * .14f, y + offset.y * .12f)) return true;

            // Crowded junctions may have several nearby physical boards. Search the view
            // before settling for the anchor-associated position. Required choices stay visible.
            for (int row = 1; row <= 5; row++)
            for (int column = 1; column <= 5; column++)
                if (TryOverlayPosition(label, column / 6f, row / 6f)) return true;
            return TryOverlayPosition(label, x, y);
        }

        bool TryOverlayPosition(SpatialRouteLabel label, float x, float y)
        {
            label.panel.position = viewer.ViewportToWorldPoint(new Vector3(
                Mathf.Clamp(x, .14f, .86f), Mathf.Clamp(y, .12f, .88f), .42f));
            FitProjection(label);
            ClampProjection(label);
            Rect bounds = ScreenRect(label.panel);
            return FitsScreen(bounds) && !OverlapsProjectedSign(bounds) &&
                (!density || !density.presentation || !density.presentation.OverlapsProtectedPanel(bounds)) &&
                !placedPanels.Any(r => r.Overlaps(bounds)) &&
                !PanelOccluded(label.panel, placement.surfaceMask);
        }

        void RefreshProjectedSigns()
        {
            projectedSigns.Clear();
            if (context.Current == null || !context.source) return;

            foreach (var sign in context.source.SignRenderers)
            {
                if (!sign || !sign.enabled || !sign.gameObject.activeInHierarchy) continue;
                Bounds bounds = sign.bounds;
                if ((bounds.center - viewer.transform.position).sqrMagnitude > maximumVisibilityDistance * maximumVisibilityDistance)
                    continue;
                Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                bool inFront = true;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 localized = new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y, (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                    Vector3 screen = viewer.WorldToScreenPoint(localized);
                    if (screen.z <= 0f) { inFront = false; break; }
                    min = Vector2.Min(min, screen);
                    max = Vector2.Max(max, screen);
                }
                if (inFront && max.x > 0 && max.y > 0 && min.x < viewer.pixelWidth && min.y < viewer.pixelHeight)
                    projectedSigns.Add(Rect.MinMaxRect(min.x - 3, min.y - 3, max.x + 3, max.y + 3));
            }
        }

        public bool TerrainOccludes(Vector3 point, float endTolerance, int mask)
        {
            Vector3 origin = viewer.transform.position;
            Vector3 delta = point - origin;
            float distance = delta.magnitude - endTolerance;
            if (distance <= 0f) return false;

            int count = Physics.RaycastNonAlloc(origin, delta.normalized, hits, distance, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (hits[i].collider is TerrainCollider) return true;

            // Vegetation can fill the ray buffer ahead of a terrain hit.
            if (count < hits.Length) return false;
            foreach (var hit in Physics.RaycastAll(origin, delta.normalized, distance, mask, QueryTriggerInteraction.Ignore))
                if (hit.collider is TerrainCollider) return true;
            return false;
        }

        public bool PanelOccluded(RectTransform panel, int mask)
        {
            Rect rect = panel.rect;
            foreach (float x in panelSamples)
            foreach (float y in panelSamples)
            {
                Vector3 point = panel.TransformPoint(new Vector3(Mathf.Lerp(rect.xMin, rect.xMax, x),
                    Mathf.Lerp(rect.yMin, rect.yMax, y), 0f));
                if (TerrainOccludes(point, .04f, mask)) return true;
            }
            return false;
        }

        bool FitsScreen(Rect rect) => rect.xMin >= 2 && rect.xMax <= viewer.pixelWidth - 2 &&
            rect.yMin >= 2 && rect.yMax <= viewer.pixelHeight - 2;

        static void Hide(SpatialRouteLabel label, string reason)
        {
            label.visible = false;
            label.suppressionReason = reason;
            label.panel.gameObject.SetActive(false);
            label.arrow.enabled = false;
            label.leader.enabled = false;
        }

        void FitProjection(SpatialRouteLabel v)
        {
            float old=v.panel.localScale.x;
            float depth=Mathf.Max(.1f,Vector3.Dot(v.panel.position-viewer.transform.position,viewer.transform.forward));
            float perPixel=2*depth*Mathf.Tan(viewer.fieldOfView*.5f*Mathf.Deg2Rad)/Mathf.Max(1,viewer.pixelHeight);
            float ideal=perPixel*targetTextPixels/42f;
            float targetHeight=v.panel.rect.height*targetTextPixels/42f;
            v.panel.localScale=Vector3.one*ideal;
            for(int i=0;i<2;i++){Rect rect=ScreenRect(v.panel);if(rect.height>.1f)v.panel.localScale*=targetHeight/rect.height;}
            ideal=v.panel.localScale.x;
            v.panel.localScale=Vector3.one*(v.poseInitialized?Mathf.Lerp(old,ideal,1-Mathf.Exp(-scaleResponse*Time.unscaledDeltaTime)):ideal);
            ClampProjection(v);
        }
        void ClampProjection(SpatialRouteLabel v)
        {
            float maxWidth=Mathf.Min(maximumPixelWidth,viewer.pixelWidth*maximumViewportWidthFraction);
            float minWidth=Mathf.Min(minimumPixelWidth,maxWidth);
            for(int i=0;i<3;i++)
            {
                Rect rect=ScreenRect(v.panel);if(rect.width<.01f||rect.height<.01f)return;
                float ratio=1;
                if(rect.width>maxWidth)ratio=Mathf.Min(ratio,maxWidth/rect.width);
                float heightLimit=density?Mathf.Max(maximumPixelHeight,maximumDensityPixelHeight):maximumPixelHeight;
                if(rect.height>heightLimit)ratio=Mathf.Min(ratio,heightLimit/rect.height);
                if(ratio>=.9999f&&rect.width<minWidth){float expansion=minWidth/rect.width;if(rect.height*expansion<=heightLimit)ratio=expansion;}
                if(Mathf.Abs(ratio-1)<.0001f)break;
                v.panel.localScale*=ratio;
            }
        }
        void DrawArrow(SpatialRouteLabel v,float distance)
        {
            Vector3 tangent=Vector3.ProjectOnPlane(v.tangent,Vector3.up).normalized,side=Vector3.Cross(Vector3.up,tangent);
            v.bearing.SetDirection(new Vector2(Vector3.Dot(tangent,Vector3.ProjectOnPlane(viewer.transform.right,Vector3.up).normalized),Vector3.Dot(tangent,Vector3.ProjectOnPlane(viewer.transform.forward,Vector3.up).normalized)));
            float perPixel=2*distance*Mathf.Tan(viewer.fieldOfView*.5f*Mathf.Deg2Rad)/Mathf.Max(1,viewer.pixelHeight);
            float length=Mathf.Min(.9f,perPixel*42);Vector3 center=v.anchor-Vector3.up*.35f,tip=center+tangent*length*.5f;
            v.arrow.widthMultiplier=Mathf.Clamp(perPixel*1.2f,.012f,.032f);v.arrow.positionCount=5;
            v.arrowPositions[0]=center-tangent*length*.5f;v.arrowPositions[1]=tip;
            v.arrowPositions[2]=tip-tangent*length*.25f+side*length*.18f;v.arrowPositions[3]=tip;v.arrowPositions[4]=tip-tangent*length*.25f-side*length*.18f;
            v.arrow.SetPositions(v.arrowPositions);
        }
        public Rect ScreenRect(RectTransform panel)
        {
            panel.GetWorldCorners(corners);Vector2 min=new Vector2(float.PositiveInfinity,float.PositiveInfinity),max=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            for(int i=0;i<4;i++){Vector3 p=viewer.WorldToScreenPoint(corners[i]);min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
    }
}
