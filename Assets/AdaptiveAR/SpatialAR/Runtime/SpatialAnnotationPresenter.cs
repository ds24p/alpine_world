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
        Transform worldRoot;

        void OnEnable(){context.Entered+=Enter;context.Exited+=Leave;if(density)density.Changed+=RefreshContent;if(navigation)navigation.RouteChanged+=RefreshContent;if(context.Current!=null)Enter();}
        void OnDisable(){if(context){context.Entered-=Enter;context.Exited-=Leave;}if(density)density.Changed-=RefreshContent;if(navigation)navigation.RouteChanged-=RefreshContent;Leave();}
        public void RefreshContent(){if(context.Current==null)return;foreach(var v in pool)if(v.root.activeSelf){var source=context.Current.branches.Find(b=>b.edgeId==v.data.edgeId);if(source!=null)v.data=navigation?navigation.Describe(source):source;SetContent(v);}}
        void Enter()
        {
            if(!worldRoot){worldRoot=new GameObject("World anchored route annotations").transform;worldRoot.SetParent(transform,false);}
            var routes=context.Outgoing().ToList();
            for(int i=0;i<routes.Count;i++)
            {
                if(i==pool.Count)pool.Add(Create());
                var v=pool[i];v.data=navigation?navigation.Describe(routes[i]):routes[i];v.root.name="AR branch — "+v.data.edgeId;
                v.anchor=placement.Position(v.data,out v.surface,out v.tangent,out v.resolved);
                v.root.transform.position=v.anchor;v.layoutOffset=Vector3.zero;v.poseInitialized=false;
                SetContent(v);v.root.SetActive(true);v.SetTarget(false,opacity);
            }
            for(int i=routes.Count;i<pool.Count;i++)pool[i].root.SetActive(false);
        }
        void SetContent(SpatialRouteLabel v)
        {
            // Preserve full route names. A bounded two-line heading is measured before sizing the card.
            int level=density?density.Level:2;bool recommended=navigation&&v.data.edgeId==navigation.RecommendedEdgeId;
            string branchName=context.Current?.branches.Find(b=>b.edgeId==v.data.edgeId)?.title??v.data.title;
            string text=density?DensityContentRules.Primary(level,recommended,navigation.DestinationName,"Via "+branchName):v.data.title;
            v.title.text=text;
            const float canvasWidth=450;
            var settings=v.title.GetGenerationSettings(new Vector2(350,0));
            float titleHeight=Mathf.Max(54,v.title.cachedTextGeneratorForLayout.GetPreferredHeight(text,settings)+8);
            string secondary=density?DensityContentRules.Secondary(level,v.data):"";v.secondary.text=secondary;v.secondary.gameObject.SetActive(secondary.Length>0);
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
            v.panel=MinimalARWidgets.Panel("Billboard label",v.root.transform,new Vector2(420,86),new Color(.025f,.075f,.08f,opacity),out v.background);
            v.group=v.panel.gameObject.AddComponent<CanvasGroup>();
            var icon=MinimalARWidgets.Rect("Directional bearing glyph",v.panel,new Vector2(52,52),new Vector2(-180,9));
            icon.localScale=Vector3.one*1.35f;
            v.bearing=icon.gameObject.AddComponent<DirectionArrowGraphic>();v.bearing.color=accent;
            v.title=MinimalARWidgets.Text("Destination",v.panel,new Vector2(330,54),new Vector2(30,10),42,new Color(.96f,.99f,.98f));
            v.secondary=MinimalARWidgets.Text("Density-specific route details",v.panel,new Vector2(390,120),new Vector2(0,-10),30,new Color(.91f,.96f,.95f));
            var shadow=v.title.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(.015f,.03f,.035f,.7f);shadow.effectDistance=new Vector2(1,-1.2f);
            v.hint=MinimalARWidgets.Text("Target hint",v.panel,new Vector2(390,22),new Vector2(0,-29),24,accent,TextAnchor.MiddleRight);
            v.arrow=Line("Actual outgoing trail direction",v.root.transform,.026f);
            v.leader=Line("Anchor leader",v.root.transform,.008f);v.leader.enabled=false;
            CreatedLabelCount++;return v;
        }
        LineRenderer Line(string name,Transform parent,float width)
        {
            var r=new GameObject(name).AddComponent<LineRenderer>();r.transform.SetParent(parent,false);
            r.sharedMaterial=lineMaterial;r.useWorldSpace=true;r.widthMultiplier=width;r.numCapVertices=2;r.numCornerVertices=2;
            r.startColor=r.endColor=accent;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;return r;
        }
        void Leave(){foreach(var v in pool)if(v.root)v.root.SetActive(false);if(details)details.Close();}
        void LateUpdate()
        {
            if(!viewer||context.Current==null)return;
            arranged.Clear();
            foreach(var v in pool)
            {
                if(!v.root.activeSelf)continue;
                if(density&&density.Level==1&&navigation&&navigation.RecommendedEdgeId!=null&&v.data.edgeId!=navigation.RecommendedEdgeId){v.suppressionReason="Density";v.visible=false;v.panel.gameObject.SetActive(false);v.arrow.enabled=false;v.leader.enabled=false;continue;}
                Vector3 viewport=viewer.WorldToViewportPoint(v.anchor);float distance=Vector3.Distance(viewer.transform.position,v.anchor);
                bool visible=!(navigation&&navigation.OffTrail)&&viewport.z>0&&viewport.x>.015f&&viewport.x<.985f&&viewport.y>.015f&&viewport.y<.985f&&distance>=minimumVisibilityDistance&&distance<=maximumVisibilityDistance;
                v.suppressionReason=distance<minimumVisibilityDistance||distance>maximumVisibilityDistance?"Distance":"OutsideView";
                if(visible&&terrainOcclusion)
                {
                    int count=Physics.RaycastNonAlloc(viewer.transform.position,(v.anchor-viewer.transform.position).normalized,hits,distance-.12f,placement.surfaceMask,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<count;i++){if(placement.ignoredPlayer&&hits[i].transform.IsChildOf(placement.ignoredPlayer))continue;v.suppressionReason="Occluded";visible=false;break;}
                }
                v.visible=visible;v.panel.gameObject.SetActive(visible);v.arrow.enabled=visible;v.leader.enabled=false;
                if(!visible)continue;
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
            // Share a small correction between overlapping labels, rather than making one jump high.
            for(int i=0;i<arranged.Count;i++)for(int j=i+1;j<arranged.Count;j++)
            {
                var a=arranged[i];var b=arranged[j];Rect ra=ScreenRect(a.panel),rb=ScreenRect(b.panel);if(!ra.Overlaps(rb))continue;
                float sign=ra.center.x<=rb.center.x?-1:1;
                float lift=density&&density.Level>=3?maximumDensityLayoutOffset:maximumLayoutLift;
                a.desiredLayoutOffset=viewer.transform.right*(sign*lift);b.desiredLayoutOffset=-a.desiredLayoutOffset;
                a.panel.position=a.anchor+Vector3.up*.18f+a.desiredLayoutOffset;b.panel.position=b.anchor+Vector3.up*.18f+b.desiredLayoutOffset;
                if(ScreenRect(a.panel).Overlaps(ScreenRect(b.panel))){a.desiredLayoutOffset-=Vector3.up*(lift*.4f);b.desiredLayoutOffset+=Vector3.up*(lift*.4f);a.panel.position=a.anchor+Vector3.up*.18f+a.desiredLayoutOffset;b.panel.position=b.anchor+Vector3.up*.18f+b.desiredLayoutOffset;}
            }
            foreach(var v in arranged)
            {
                v.layoutOffset=v.poseInitialized?Vector3.MoveTowards(v.layoutOffset,v.desiredLayoutOffset,3*Time.unscaledDeltaTime):v.desiredLayoutOffset;
                v.panel.position=v.anchor+Vector3.up*.18f+v.layoutOffset;
                // Recheck the actual quad after orientation/layout, not its radial distance.
                ClampProjection(v);
                // Keep the readable quad off the visible walking surface while retaining the branch anchor.
                if(density&&density.presentation){density.presentation.RefreshTrailCorridors();var corridors=density.presentation.ProjectedTrailCorridors;
                    for(int step=0;step<4&&corridors.Any(r=>r.Overlaps(ScreenRect(v.panel)));step++)v.panel.position+=Vector3.up*.25f;
                    v.layoutOffset=v.panel.position-(v.anchor+Vector3.up*.18f);
                }
                Rect rect=ScreenRect(v.panel);
                if(v.layoutOffset.sqrMagnitude>.01f){v.leader.enabled=true;v.leader.positionCount=2;v.leader.SetPosition(0,v.anchor);v.leader.SetPosition(1,v.panel.position);}
                if(rect.xMin<2||rect.xMax>viewer.pixelWidth-2||rect.yMin<2||rect.yMax>viewer.pixelHeight-2)
                {v.suppressionReason="Overlap";v.visible=false;v.panel.gameObject.SetActive(false);v.arrow.enabled=false;v.leader.enabled=false;continue;}
                DrawArrow(v,Vector3.Distance(viewer.transform.position,v.anchor));v.poseInitialized=true;
            }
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
