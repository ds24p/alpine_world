using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using AdaptiveAR.Spatial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Alpine.PhaseB.Editor
{
    // Explicit, repeatable overlay on the B13 bake. Apply again only to an original-height bake.
    public static class Viewpoint4TerrainCorrection
    {
        const string Canonical = "Assets/Alpine/PhaseB/Generated/Full-20261203-133013";
        const int HeightIntervals = 32766;
        static readonly (string asset, string segment, int x, int z, int original, int delta)[] Cells =
        {
            ("Terrain_0_1.asset", "trail-118105-136053-5A190C75", 870, 862, 5372, -1),
            ("Terrain_1_2.asset", "trail-136053-141223-028DB081", 138, 258, 5299, 1)
        };
        static readonly (string asset, string segment, int x, int z, int original, int delta)[] FinalCells =
        {
            ("Terrain_0_2.asset", "trail-146787-169941-0FC0631C", 550, 244, 13018, -1),
            ("Terrain_1_1.asset", "trail-98649-111998-76287C3B", 282, 729, 7915, 1),
            ("Terrain_1_1.asset", "trail-98649-111998-76287C3B", 288, 722, 7975, -1),
            ("Terrain_2_2.asset", "trail-159402-160851-57E3BCBA", 781, 310, 6107, -1),
            ("Terrain_2_2.asset", "trail-139353-141405-188DF235", 590, 125, 4025, -1)
        };

        static HikingNetwork RequireCleanScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty ||
                scene.path != Canonical + "/AlpineHikingWorld.unity")
                throw new InvalidOperationException("Open the saved canonical hiking scene in Edit Mode.");
            return UnityEngine.Object.FindAnyObjectByType<HikingNetwork>();
        }

        [MenuItem("Alpine/Phase B/Viewpoint 4/Apply Approved Height Cells")]
        static void ApplyMenu() => Debug.Log(string.Join("\n", ApplyApprovedCells()));

        public static string[] ApplyApprovedCells()
        {
            var network = RequireCleanScene();
            var passes = new List<string>();
            var assets = Cells.Select(c => AssetDatabase.LoadAssetAtPath<TerrainData>(Canonical + "/" + c.asset)).ToArray();
            for (int i = 0; i < Cells.Length; i++)
            {
                var cell = Cells[i];
                var data = assets[i];
                if (!data || data.heightmapResolution != 1025 || data.size.y != 1400f ||
                    HeightIndex(data, cell.x, cell.z) != cell.original ||
                    network.segments.Single(s => s.id == cell.segment).complete)
                    throw new InvalidOperationException("Original bake precondition failed for " + cell.asset);
                var terrain = network.world.tiles.Single(t => t.terrain.terrainData == data).terrain;
                if (terrain.GetComponent<TerrainCollider>().terrainData != data)
                    throw new InvalidOperationException("Terrain and collider assets differ for " + cell.asset);
            }
            for (int i = 0; i < Cells.Length; i++)
            {
                var cell = Cells[i];
                var data = assets[i];
                int size = data.heightmapResolution;
                var before = data.GetHeights(0, 0, size, size);
                var paint = PaintHash(data);
                // SetHeights takes x/z offsets; arrays are indexed [z,x].
                data.SetHeights(cell.x, cell.z, new[,] { { (cell.original + cell.delta) / (float)HeightIntervals } });
                VerifyCell(data, before, paint, cell.x, cell.z, cell.original + cell.delta);
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssetIfDirty(data);
                AssetDatabase.ImportAsset(Canonical + "/" + cell.asset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                data = AssetDatabase.LoadAssetAtPath<TerrainData>(Canonical + "/" + cell.asset);
                VerifyCell(data, before, paint, cell.x, cell.z, cell.original + cell.delta);
                passes.Add($"{cell.asset} ({cell.x},{cell.z}) {cell.original} → {cell.original + cell.delta}; exactly one sample changed; paint verified.");
            }
            return passes.ToArray();
        }

        static int HeightIndex(TerrainData data, int x, int z) =>
            Mathf.RoundToInt(data.GetHeights(x, z, 1, 1)[0, 0] * HeightIntervals);

        static byte[] PaintHash(TerrainData data)
        {
            var alpha = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
            var bytes = new byte[Buffer.ByteLength(alpha)];
            Buffer.BlockCopy(alpha, 0, bytes, 0, bytes.Length);
            using var sha = SHA256.Create();
            return sha.ComputeHash(bytes);
        }

        static void VerifyCell(TerrainData data, float[,] before, byte[] paint, int x, int z, int expected)
            => VerifyCells(data, before, paint, new Dictionary<Vector2Int, int> { [new Vector2Int(x,z)] = expected });

        static void VerifyCells(TerrainData data, float[,] before, byte[] paint, Dictionary<Vector2Int,int> expected)
        {
            int size = data.heightmapResolution;
            var after = data.GetHeights(0, 0, size, size);
            int differences = 0;
            for (int row = 0; row < size; row++)
            for (int column = 0; column < size; column++)
                if (before[row, column] != after[row, column])
                {
                    if (!expected.TryGetValue(new Vector2Int(column,row), out int index) ||
                        Mathf.RoundToInt(after[row,column]*HeightIntervals) != index)
                        throw new InvalidOperationException($"Unexpected height change at ({column},{row}) in {data.name}");
                    differences++;
                }
            if (differences != expected.Count || !paint.SequenceEqual(PaintHash(data)))
                throw new InvalidOperationException("Unexpected height or paint change in " + data.name);
        }

        public static string[] ApplyFinalSegment(string id)
        {
            var network=RequireCleanScene();
            var cells=FinalCells.Where(c=>c.segment==id).ToArray();
            if(cells.Length==0) throw new ArgumentException("Segment is outside the approved final batch.",nameof(id));
            var affected=network.segments.Single(s=>s.id==id);
            if(affected.complete) throw new InvalidOperationException("Segment is already complete.");
            string path=Canonical+"/"+cells[0].asset;
            var data=AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            if(!data||data.heightmapResolution!=1025||data.size.y!=1400f||
                cells.Any(c=>c.asset!=cells[0].asset||HeightIndex(data,c.x,c.z)!=c.original))
                throw new InvalidOperationException("Original native height precondition failed.");
            var terrain=network.world.tiles.Single(t=>t.terrain.terrainData==data).terrain;
            if(terrain.GetComponent<TerrainCollider>().terrainData!=data)
                throw new InvalidOperationException("Terrain and collider assets differ.");
            var before=PhaseBValidation.Measure(network,affected,affected.design);
            var previous=network.segments.ToDictionary(s=>s.id,s=>{
                var result=PhaseBValidation.Measure(network,s,s.design);
                return PhaseBValidation.Accepted(network,s,result.grade,result.crossfall,result.mismatch);
            });
            if(previous[id]) throw new InvalidOperationException("The selected segment already passes native terrain validation.");
            var original=File.ReadAllBytes(path);
            int size=data.heightmapResolution;
            var heights=data.GetHeights(0,0,size,size);
            var paint=PaintHash(data);
            var expected=cells.ToDictionary(c=>new Vector2Int(c.x,c.z),c=>c.original+c.delta);
            try
            {
                foreach(var c in cells)
                    data.SetHeights(c.x,c.z,new[,]{{(c.original+c.delta)/(float)HeightIntervals}});
                VerifyCells(data,heights,paint,expected);
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssetIfDirty(data);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                data=AssetDatabase.LoadAssetAtPath<TerrainData>(path);
                VerifyCells(data,heights,paint,expected);
                Physics.SyncTransforms();
                foreach(var s in network.segments)
                {
                    var now=PhaseBValidation.Measure(network,s,s.design);
                    if(PhaseBValidation.Accepted(network,s,now.grade,now.crossfall,now.mismatch)!=(s.id==id||previous[s.id]))
                        throw new InvalidOperationException($"Unexpected saved validation outcome for {s.id}: {now}");
                }
                var profile=RefreshLocalProfile(network,affected,cells,out float colliderGap);
                var after=PhaseBValidation.Measure(network,affected,profile);
                if(!PhaseBValidation.Accepted(network,affected,after.grade,after.crossfall,after.mismatch)||colliderGap>.002f)
                    throw new InvalidOperationException($"Saved profile/collider failed: {after}; collider difference {colliderGap}");
                return new[]{id+$": {before.grade:F4}° → {after.grade:F4}°; crossfall {after.crossfall:F4}°; mismatch {after.mismatch:F5} m; collider gap {colliderGap:F6} m.",
                    string.Join("; ",cells.Select(c=>$"{c.asset} ({c.x},{c.z}): {c.original} → {c.original+c.delta}"))+
                    "; exact full-grid diff and paint hash verified after reimport; every other segment retained its validation status."};
            }
            catch
            {
                File.WriteAllBytes(path,original);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                if(!original.SequenceEqual(File.ReadAllBytes(path)))
                    throw new InvalidOperationException("Individual terrain rollback failed verification.");
                throw;
            }
        }

        static List<Vector3> RefreshLocalProfile(HikingNetwork network,WalkingSegment segment,
            IEnumerable<(string asset,string segment,int x,int z,int original,int delta)> cells,out float colliderGap)
        {
            var profile=new List<Vector3>(segment.design);
            colliderGap=0;
            foreach(var c in cells)
            {
                var data=AssetDatabase.LoadAssetAtPath<TerrainData>(Canonical+"/"+c.asset);
                if(HeightIndex(data,c.x,c.z)!=c.original+c.delta)
                    throw new InvalidOperationException("Saved native height does not match "+c.asset);
                var terrain=network.world.tiles.Single(t=>t.terrain.terrainData==data).terrain;
                var collider=terrain.GetComponent<TerrainCollider>();
                if(collider.terrainData!=data)throw new InvalidOperationException("Terrain/collider asset mismatch.");
                float step=data.heightmapScale.x;
                var center=terrain.transform.position+new Vector3(c.x*step,0,c.z*data.heightmapScale.z);
                for(int i=0;i<profile.Count;i++)
                {
                    var p=profile[i];
                    if(Mathf.Abs(p.x-center.x)<step&&Mathf.Abs(p.z-center.z)<step)
                        profile[i]=new Vector3(p.x,network.world.Height(p),p.z);
                    if(i==0||Mathf.Abs(p.x-center.x)>6||Mathf.Abs(p.z-center.z)>6)continue;
                    var side=Vector3.Cross(Vector3.up,p-segment.design[i-1]).normalized;
                    for(int lane=-2;lane<=2;lane++)
                    {
                        var sample=p+side*(lane*segment.walkingWidth*.25f);
                        if(!collider.Raycast(new Ray(sample+Vector3.up*3,Vector3.down),out var hit,6f))
                            throw new InvalidOperationException("Missing local collider along "+segment.id);
                        colliderGap=Mathf.Max(colliderGap,Mathf.Abs(hit.point.y-network.world.Height(sample)));
                    }
                }
            }
            return profile;
        }

        public static string[] SynchronizeFinalBatch()
        {
            var network=RequireCleanScene();
            var nav=UnityEngine.Object.FindAnyObjectByType<DestinationNavigation>();
            var results=new List<string>();
            var designs=new Dictionary<string,List<Vector3>>();
            foreach(var group in FinalCells.GroupBy(c=>c.segment))
            {
                if(group.Any(c=>HeightIndex(AssetDatabase.LoadAssetAtPath<TerrainData>(Canonical+"/"+c.asset),c.x,c.z)!=c.original+c.delta))
                    continue;
                var s=network.segments.Single(segment=>segment.id==group.Key);
                var profile=RefreshLocalProfile(network,s,group,out float colliderGap);
                var measure=PhaseBValidation.Measure(network,s,profile);
                if(!PhaseBValidation.Accepted(network,s,measure.grade,measure.crossfall,measure.mismatch)||colliderGap>.002f)
                    throw new InvalidOperationException("Saved segment is not ready to synchronize: "+s.id);
                designs.Add(s.id,profile);
            }
            if(designs.Count==0)throw new InvalidOperationException("No individually applied approved corrections found.");
            foreach(var s in network.segments.Where(s=>designs.ContainsKey(s.id)))
            {
                s.design=designs[s.id];
                network.graph.edges.Single(e=>e.id==s.id).points=new List<Vector3>(s.design);
                s.complete=true;
                s.reviewReason="";
            }
            nav.source.Refresh();
            var router=new HikingRouter(nav.source);
            var signs=UnityEngine.Object.FindObjectsByType<Alpine.HikingSignpost>(FindObjectsInactive.Include);
            int reviewed=0;
            foreach(var board in network.boards)
            {
                var route=router.Find(board.junctionId,board.destinationId);
                if(!router.Validate(route)||!route.edges.Any(designs.ContainsKey))continue;
                reviewed++;
                if(board.firstEdge==route.edges[0]&&Mathf.Abs(board.distance-route.distance)<=.02f&&
                    Mathf.Abs(board.ascent-route.ascent)<=.02f&&board.minutes==route.Minutes&&
                    (int)board.difficulty==route.difficulty)continue;
                var sign=signs.Single(s=>s.junctionId==board.junctionId&&s.destinationId==board.destinationId);
                var edge=router.edges[route.edges[0]];
                bool forward=edge.from==board.junctionId;
                var direction=forward?edge.points[1]-edge.points[0]:edge.points[edge.points.Count-2]-edge.points[edge.points.Count-1];
                direction=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
                board.firstEdge=edge.id;
                board.direction=sign.routeDirection=direction;
                sign.transform.rotation=Quaternion.LookRotation(Vector3.Cross(direction,Vector3.up),Vector3.up);
                board.distance=sign.distanceMeters=route.distance;
                board.ascent=sign.ascentMeters=route.ascent;
                board.minutes=route.Minutes;
                board.difficulty=(TrailDifficulty)route.difficulty;
                foreach(var label in sign.GetComponentsInChildren<TextMesh>(true))
                    label.text=router.nodes[board.destinationId].name+"\n"+$"{route.distance/1000f:F2} km  {route.Minutes} min  {board.difficulty}";
                results.Add("Updated "+board.id);
            }
            results.Add($"Validated {reviewed} boards using the repaired edges.");
            EditorUtility.SetDirty(network.graph);
            EditorSceneManager.MarkSceneDirty(network.gameObject.scene);
            PhaseBValidation.VerifyActive();
            return results.ToArray();
        }

        [MenuItem("Alpine/Phase B/Viewpoint 4/Validate and Synchronize Approved Repair")]
        static void ValidateMenu() => Debug.Log(string.Join("\n", ValidateAndSynchronize()));

        public static string[] ValidateAndSynchronize()
        {
            var network = RequireCleanScene();
            var nav = UnityEngine.Object.FindAnyObjectByType<DestinationNavigation>();
            var results = new List<string>();
            var designs = new Dictionary<string, List<Vector3>>();
            Physics.SyncTransforms();
            foreach (var cell in Cells)
            {
                var data = AssetDatabase.LoadAssetAtPath<TerrainData>(Canonical + "/" + cell.asset);
                var terrain = network.world.tiles.Single(t => t.terrain.terrainData == data).terrain;
                var collider = terrain.GetComponent<TerrainCollider>();
                if (HeightIndex(data, cell.x, cell.z) != cell.original + cell.delta || collider.terrainData != data)
                    throw new InvalidOperationException("Prerequisite saved height/collider failed for " + cell.asset);
                var segment = network.segments.Single(s => s.id == cell.segment);
                var original = PhaseBValidation.Measure(network, segment, segment.design);
                if (!PhaseBValidation.Accepted(network, segment, original.grade, original.crossfall, original.mismatch))
                    throw new InvalidOperationException($"Saved terrain failed {cell.segment}: {original}");
                var origin = terrain.transform.position;
                float step = data.heightmapScale.x;
                var point = origin + new Vector3(cell.x * step, 0, cell.z * data.heightmapScale.z);
                var profile = new List<Vector3>(segment.design);
                int changed = 0;
                float colliderDifference = 0f;
                for (int i = 0; i < profile.Count; i++)
                {
                    var p = profile[i];
                    if (Mathf.Abs(p.x - point.x) < step && Mathf.Abs(p.z - point.z) < step)
                    {
                        profile[i] = new Vector3(p.x, network.world.Height(p), p.z);
                        if (profile[i] != p) changed++;
                    }
                    if (i == 0 || Vector2.Distance(new Vector2(p.x, p.z), new Vector2(point.x, point.z)) > 6f) continue;
                    var side = Vector3.Cross(Vector3.up, p - segment.design[i - 1]).normalized;
                    for (int lane = -2; lane <= 2; lane++)
                    {
                        var sample = p + side * (lane * segment.walkingWidth * .25f);
                        if (!collider.Raycast(new Ray(sample + Vector3.up * 3, Vector3.down), out var hit, 6f))
                            throw new InvalidOperationException("Missing local collider along " + cell.segment);
                        colliderDifference = Mathf.Max(colliderDifference, Mathf.Abs(hit.point.y - network.world.Height(sample)));
                    }
                }
                var updated = PhaseBValidation.Measure(network, segment, profile);
                if (!PhaseBValidation.Accepted(network, segment, updated.grade, updated.crossfall, updated.mismatch) || colliderDifference > .002f)
                    throw new InvalidOperationException($"Saved profile/collider failed {cell.segment}: {updated}, collider difference {colliderDifference}");
                designs.Add(cell.segment, profile);
                results.Add($"{cell.segment}: grade {updated.grade:F4}°, crossfall {updated.crossfall:F4}°, mismatch {updated.mismatch:F5} m, collider difference {colliderDifference:F6} m, {changed} centerline elevations refreshed.");
            }

            var previousRejected = new HashSet<string>(network.segments.Where(s => !s.complete).Select(s => s.id));
            foreach (var segment in network.segments)
            {
                var points = designs.TryGetValue(segment.id, out var updated) ? updated : segment.design;
                var m = PhaseBValidation.Measure(network, segment, points);
                bool expected = !previousRejected.Contains(segment.id) || designs.ContainsKey(segment.id);
                if (PhaseBValidation.Accepted(network, segment, m.grade, m.crossfall, m.mismatch) != expected)
                    throw new InvalidOperationException("Unexpected validation outcome for " + segment.id);
            }

            foreach (var segment in network.segments.Where(s => designs.ContainsKey(s.id)))
            {
                segment.design = designs[segment.id];
                network.graph.edges.Single(e => e.id == segment.id).points = new List<Vector3>(segment.design);
                segment.complete = true;
                segment.reviewReason = "";
            }
            nav.source.Refresh();
            var router = new HikingRouter(nav.source);
            var boards = network.boards.Where(b => b.destinationId == "view-04").ToArray();
            if (boards.Length != 11) throw new InvalidOperationException("Expected 11 Viewpoint 4 boards.");
            var signs = UnityEngine.Object.FindObjectsByType<Alpine.HikingSignpost>(FindObjectsInactive.Include);
            int corrected = 0;
            foreach (var board in boards)
            {
                var route = router.Find(board.junctionId, board.destinationId);
                if (!router.Validate(route) || route.edges[0] != board.firstEdge)
                    throw new InvalidOperationException("Unexpected change in direction for " + board.id);
                var sign = signs.Single(s => s.junctionId == board.junctionId && s.destinationId == board.destinationId);
                if (Mathf.Abs(board.distance - route.distance) <= .02f && Mathf.Abs(board.ascent - route.ascent) <= .02f &&
                    board.minutes == route.Minutes && (int)board.difficulty == route.difficulty &&
                    Mathf.Abs(sign.distanceMeters - route.distance) <= .02f && Mathf.Abs(sign.ascentMeters - route.ascent) <= .02f)
                    continue;
                board.distance = sign.distanceMeters = route.distance;
                board.ascent = sign.ascentMeters = route.ascent;
                board.minutes = route.Minutes;
                board.difficulty = (TrailDifficulty)route.difficulty;
                foreach (var label in sign.GetComponentsInChildren<TextMesh>(true))
                    label.text = router.nodes[board.destinationId].name + "\n" +
                        $"{route.distance / 1000f:F2} km  {route.Minutes} min  {board.difficulty}";
                corrected++;
            }
            results.Add($"Validated all {boards.Length} Viewpoint 4 boards; refreshed {corrected}.");
            EditorUtility.SetDirty(network.graph);
            EditorSceneManager.MarkSceneDirty(network.gameObject.scene);
            PhaseBValidation.VerifyActive();
            return results.ToArray();
        }
    }
}
