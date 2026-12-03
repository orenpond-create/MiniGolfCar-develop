using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the ball + car test hole in Assets/Scenes/TestScene6_BallCourseAndCar.unity.
// Run:  Tools > MiniCarGolf > Build Ball + Car Course Scene
//
// Layout (after the user's sketch, 2026-12-02):
//   raised tee -> smooth ramp down -> short flat -> 90 degree RIGHT turn -> the lane widens to 2.5 m ->
//   wide area with obstacles sized for the ball-sized car (pipes, ramps) -> 90 degree LEFT turn ->
//   short straight -> cup section with the hole -> end wall.
//
// Like the ball course, floor and rails are swept along one sampled centre line (no seams), but here
// every sample also has its own width, so the lane can widen smoothly. Re-running replaces the
// "BallCarCourse" object only; an old "BallCourse" object (copied from TestScene5) is switched off,
// not deleted. The ball's own settings (shot power etc.) are NOT touched - only its start position.
// Meshes go to Assets/BallCarCourse/Meshes; materials are shared with the ball course (Assets/BallCourse).
public static class BallCarCourseBuilder
{
    const string ScenePath = "Assets/Scenes/TestScene6_BallCourseAndCar.unity";
    const string MeshFolder = "Assets/BallCarCourse/Meshes";
    const string RootName = "BallCarCourse";
    const string OldRootName = "BallCourse";
    const string BallPath = "GameZone/Player/PlayerBall";
    const string CourseLayerName = "Background";   // must be in the car's groundMask

    const float BallRadius = 0.02135f;

    // --- Physics feel (same as the ball course) ---
    const float GreenFriction = 0.4f;
    const float RailFriction = 0.2f;
    const float RailBounce = 0.6f;

    // --- Cross-section ---
    const float NarrowWidth = 1.0f;        // tee, ramp and first turn
    const float WideWidth = 2.5f;          // obstacle area, left turn and cup section
    const float BaseHeight = 0.1f;         // lane surface above the ground; the cup sinks into this
    const float TeeHeight = 0.6f;
    const float RailHeight = 0.08f;
    const float RailThickness = 0.06f;
    const float SampleStep = 0.05f;

    // --- Path. Starts at the origin heading +Z ---
    const float TeeLength = 3.0f;
    const float RampLength = 2.5f;         // smooth (cosine) drop from TeeHeight to BaseHeight, max slope ~17 degrees
    const float FlatLength = 1.0f;
    const float Turn1Radius = 1.5f;        // 90 degrees right
    const float WidenLength = 1.0f;        // NarrowWidth -> WideWidth (smooth)
    const float ObstacleAreaLength = 6.0f;
    const float Turn2Radius = 2.0f;        // 90 degrees left (centre line; inner edge at 2.0 - 1.25 = 0.75 m)
    const float PreCupLength = 1.5f;
    const float CupSectionLength = 1.5f;

    // --- Cup. Must be wider than the larger of the ball (4.27 cm) and the car (~5.1 cm long) ---
    const float CupRadius = 0.054f;        // 108 mm, regulation
    const float CupDepth = 0.1f;           // = BaseHeight, so the cup reaches the ground
    const float CupFromEnd = 0.5f;
    const int CupSegments = 32;

    // --- Obstacles for the ball-sized car ---
    // Sizes are the TestScene4 test course scaled by the car's size ratio (5.1 cm car / 3.45 m Hummer at
    // scale 0.5), so the small car meets them the way the big car met the originals. Lane widths are NOT
    // scaled: each obstacle lane is 1 m wide so it is easy to drive (or roll) into.
    const float ObstacleScale = 0.01485f;
    const float ObstacleLaneWidth = 1.0f;
    static readonly float[] ObstacleLaneOffset = { -0.6f, 0.6f };   // across the lane (+ = right of travel)
    const float PipesAt = 1.0f;            // distance into the obstacle area
    static readonly float[] PipeDiameter = { 0.3f * ObstacleScale, 0.6f * ObstacleScale };   // half buried: height = diameter / 2
    static readonly float[] PipeSpacing = { 1.2f * ObstacleScale, 2.0f * ObstacleScale };
    static readonly int[] PipeCount = { 12, 8 };
    const float RampsAt = 3.0f;
    static readonly float[] RampAngles = { 10f, 20f };
    const float RampRun = 6f * ObstacleScale;   // horizontal length; height = run * tan(angle); vertical back (a jump)

    struct PathSample
    {
        public Vector3 pos;    // centre line; pos.y = lane surface height
        public Vector3 dir;    // horizontal heading (unit)
        public float width;    // lane width at this sample
    }

    [MenuItem("Tools/MiniCarGolf/Build Ball + Car Course Scene")]
    public static void Build()
    {
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        var scene = EditorSceneManager.GetActiveScene();

        BallCourseBuilder.EnsureFolder("Assets", "BallCarCourse");
        BallCourseBuilder.EnsureFolder("Assets/BallCarCourse", "Meshes");
        BallCourseBuilder.EnsureFolder("Assets", "BallCourse");
        BallCourseBuilder.EnsureFolder("Assets/BallCourse", "Materials");
        BallCourseBuilder.EnsureFolder("Assets/BallCourse", "Physics");

        int layer = LayerMask.NameToLayer(CourseLayerName);
        if (layer < 0) layer = 0;

        GameObject old = GameObject.Find(RootName);
        if (old != null)
            Object.DestroyImmediate(old);
        GameObject oldBallCourse = GameObject.Find(OldRootName);
        if (oldBallCourse != null)
            oldBallCourse.SetActive(false);

        Material greenMat = BallCourseBuilder.GetMaterial("Green", new Color(0.25f, 0.6f, 0.25f));
        Material railMat = BallCourseBuilder.GetMaterial("Rail", new Color(0.6f, 0.15f, 0.15f));
        Material cupMat = BallCourseBuilder.GetMaterial("Cup", new Color(0.08f, 0.08f, 0.08f));
        Material rampMat = BallCourseBuilder.GetMaterial("CarRamp", new Color(0.2f, 0.6f, 0.9f));     // same colours as the TestScene4 course
        Material pipeMat = BallCourseBuilder.GetMaterial("CarPipes", new Color(0.8f, 0.2f, 0.8f));
        PhysicMaterial greenPhys = BallCourseBuilder.GetPhysicMaterial("Green", GreenFriction, 0f);
        PhysicMaterial railPhys = BallCourseBuilder.GetPhysicMaterial("Rail", RailFriction, RailBounce);

        List<PathSample> path = BuildPath(out int wideStart, out int cupStart);

        GameObject root = new GameObject(RootName);

        CreateMeshObject("LaneFloor", root.transform, SaveMesh(BuildFloorMesh(path, cupStart), "LaneFloor"), greenMat, greenPhys);
        CreateMeshObject("Rails", root.transform, SaveMesh(BuildRailsMesh(path), "Rails"), railMat, railPhys);

        PathSample first = path[0];
        PathSample last = path[path.Count - 1];
        CreateWall("StartWall", root.transform, first.pos - first.dir * (RailThickness * 0.5f), first.dir, first.width, first.pos.y + RailHeight, railMat, railPhys);
        CreateWall("EndWall", root.transform, last.pos + last.dir * (RailThickness * 0.5f), last.dir, last.width, last.pos.y + RailHeight, railMat, railPhys);

        BuildCupSection(root.transform, path[cupStart], last, greenMat, greenPhys, cupMat);
        BuildObstacles(root.transform, path[wideStart], rampMat, pipeMat, greenPhys);

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = layer;
            t.gameObject.isStatic = true;
        }

        PlaceBall(first);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Ball + car course built in " + ScenePath + " (" + path.Count + " path samples).");
    }

    // ---------------------------------------------------------------- path
    static List<PathSample> BuildPath(out int wideStart, out int cupStart)
    {
        var samples = new List<PathSample>();
        Vector3 p = Vector3.zero;
        Vector3 dir = Vector3.forward;
        float h = TeeHeight;
        float w = NarrowWidth;

        void Add() => samples.Add(new PathSample { pos = new Vector3(p.x, h, p.z), dir = dir, width = w });

        // Height and width ease smoothly (cosine) from their current values to the targets.
        void Straight(float length, float heightTo, float widthTo)
        {
            float heightFrom = h, widthFrom = w;
            int n = Mathf.Max(1, Mathf.CeilToInt(length / SampleStep));
            for (int i = 1; i <= n; i++)
            {
                float t = (1f - Mathf.Cos(Mathf.PI * i / (float)n)) * 0.5f;
                p += dir * (length / n);
                h = heightFrom + (heightTo - heightFrom) * t;
                w = widthFrom + (widthTo - widthFrom) * t;
                Add();
            }
        }

        // degrees > 0 turns right, < 0 turns left
        void Turn(float radius, float degrees)
        {
            Vector3 side = BallCourseBuilder.RightOf(dir) * Mathf.Sign(degrees);
            Vector3 centre = p + side * radius;
            int n = Mathf.Max(1, Mathf.CeilToInt(radius * Mathf.Abs(degrees) * Mathf.Deg2Rad / SampleStep));
            Quaternion step = Quaternion.Euler(0f, degrees / n, 0f);   // positive Y = clockwise from above = right
            for (int i = 1; i <= n; i++)
            {
                p = centre + step * (p - centre);
                dir = (step * dir).normalized;
                Add();
            }
        }

        Add();
        Straight(TeeLength, TeeHeight, NarrowWidth);
        Straight(RampLength, BaseHeight, NarrowWidth);
        Straight(FlatLength, BaseHeight, NarrowWidth);
        Turn(Turn1Radius, 90f);
        Straight(WidenLength, BaseHeight, WideWidth);
        wideStart = samples.Count - 1;
        Straight(ObstacleAreaLength, BaseHeight, WideWidth);
        Turn(Turn2Radius, -90f);
        Straight(PreCupLength, BaseHeight, WideWidth);
        cupStart = samples.Count - 1;
        Straight(CupSectionLength, BaseHeight, WideWidth);
        return samples;
    }

    // ---------------------------------------------------------------- meshes
    static Mesh BuildFloorMesh(List<PathSample> path, int endIndex)
    {
        var left = new List<Vector3>();
        var right = new List<Vector3>();
        var facing = new List<Vector3>();
        for (int i = 0; i <= endIndex; i++)
        {
            Vector3 r = BallCourseBuilder.RightOf(path[i].dir) * (path[i].width * 0.5f);
            left.Add(path[i].pos - r);
            right.Add(path[i].pos + r);
            facing.Add(Vector3.up);
        }
        var v = new List<Vector3>();
        var t = new List<int>();
        BallCourseBuilder.AddStrip(v, t, left, right, facing);
        return BallCourseBuilder.MakeMesh("LaneFloor", v, t);
    }

    // Each rail: inner face (toward the lane), top, and outer face down to the ground.
    static Mesh BuildRailsMesh(List<PathSample> path)
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        foreach (float side in new[] { -1f, 1f })
        {
            var innerBottom = new List<Vector3>();
            var innerTop = new List<Vector3>();
            var outerTop = new List<Vector3>();
            var outerBottom = new List<Vector3>();
            var toLane = new List<Vector3>();
            var up = new List<Vector3>();
            var outward = new List<Vector3>();
            foreach (PathSample s in path)
            {
                Vector3 r = BallCourseBuilder.RightOf(s.dir) * side;
                float hw = s.width * 0.5f;
                Vector3 inner = s.pos + r * hw;
                Vector3 outer = s.pos + r * (hw + RailThickness);
                innerBottom.Add(inner);
                innerTop.Add(inner + Vector3.up * RailHeight);
                outerTop.Add(outer + Vector3.up * RailHeight);
                outerBottom.Add(new Vector3(outer.x, 0f, outer.z));
                toLane.Add(-r);
                up.Add(Vector3.up);
                outward.Add(r);
            }
            BallCourseBuilder.AddStrip(v, t, innerBottom, innerTop, toLane);
            BallCourseBuilder.AddStrip(v, t, innerTop, outerTop, up);
            BallCourseBuilder.AddStrip(v, t, outerTop, outerBottom, outward);
        }
        return BallCourseBuilder.MakeMesh("Rails", v, t);
    }

    // Wedge: slope up from the front edge (local z = 0) to a vertical back at z = run. Width along local X.
    static Mesh BuildWedgeMesh(string name, float width, float run, float height)
    {
        float hw = width * 0.5f;
        Vector3 a = new Vector3(-hw, 0f, 0f), b = new Vector3(hw, 0f, 0f);
        Vector3 c = new Vector3(-hw, 0f, run), d = new Vector3(hw, 0f, run);
        Vector3 e = new Vector3(-hw, height, run), f = new Vector3(hw, height, run);
        var v = new List<Vector3>();
        var t = new List<int>();
        void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 facing)
        {
            int i = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
            BallCourseBuilder.AddQuad(v, t, i, i + 1, i + 2, i + 3, facing);
        }
        void Tri(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 facing)
        {
            int i = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2);
            BallCourseBuilder.AddTri(v, t, i, i + 1, i + 2, facing);
        }
        Quad(a, b, f, e, new Vector3(0f, run, -height));   // slope
        Quad(c, d, f, e, Vector3.forward);                   // vertical back
        Quad(a, b, d, c, Vector3.down);                      // bottom
        Tri(a, c, e, Vector3.left);
        Tri(b, d, f, Vector3.right);
        return BallCourseBuilder.MakeMesh(name, v, t);
    }

    // ---------------------------------------------------------------- objects
    static void BuildCupSection(Transform root, PathSample start, PathSample end, Material greenMat, PhysicMaterial greenPhys, Material cupMat)
    {
        Vector3 centre = (start.pos + end.pos) * 0.5f;
        GameObject section = new GameObject("CupSection");
        section.transform.SetParent(root, false);
        section.transform.position = new Vector3(centre.x, BaseHeight, centre.z);
        section.transform.rotation = Quaternion.LookRotation(start.dir, Vector3.up);

        Vector2 holeLocal = new Vector2(0f, CupSectionLength * 0.5f - CupFromEnd);   // local Z points toward the end wall
        Mesh plate = BallCourseBuilder.BuildPlateWithHole(start.width, CupSectionLength, holeLocal, CupRadius, CupSegments);
        CreateMeshObject("Plate", section.transform, SaveMesh(plate, "CupPlate"), greenMat, greenPhys);

        GameObject cup = CreateMeshObject("Cup", section.transform, SaveMesh(BallCourseBuilder.BuildCupMesh(CupRadius, CupDepth, CupSegments), "Cup"), cupMat, greenPhys);
        cup.transform.localPosition = new Vector3(holeLocal.x, 0f, holeLocal.y);

        GameObject trigger = new GameObject("CupTrigger");
        trigger.transform.SetParent(cup.transform, false);
        trigger.transform.localPosition = new Vector3(0f, -CupDepth + 0.03f, 0f);
        BoxCollider box = trigger.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(CupRadius * 1.4f, 0.04f, CupRadius * 1.4f);
        trigger.AddComponent<BallCupTrigger>();
    }

    // Obstacle area: a frame at the start of the wide section, local +Z = direction of travel, local +X = right.
    static void BuildObstacles(Transform root, PathSample start, Material rampMat, Material pipeMat, PhysicMaterial phys)
    {
        GameObject area = new GameObject("CarObstacles");
        area.transform.SetParent(root, false);
        area.transform.position = new Vector3(start.pos.x, BaseHeight, start.pos.z);
        area.transform.rotation = Quaternion.LookRotation(start.dir, Vector3.up);

        // Pipes: two lanes (small/close, big/far apart), cylinders lying across the lane, half buried.
        for (int lane = 0; lane < PipeDiameter.Length; lane++)
        {
            float d = PipeDiameter[lane];
            for (int i = 0; i < PipeCount[lane]; i++)
            {
                GameObject pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pipe.name = "Pipe_L" + lane + "_" + i;
                pipe.transform.SetParent(area.transform, false);
                pipe.transform.localPosition = new Vector3(ObstacleLaneOffset[lane], 0f, PipesAt + i * PipeSpacing[lane]);
                pipe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);                     // lay the cylinder along local X
                pipe.transform.localScale = new Vector3(d, ObstacleLaneWidth * 0.5f, d);           // primitive cylinder is 2 units tall
                pipe.GetComponent<Renderer>().sharedMaterial = pipeMat;
                Object.DestroyImmediate(pipe.GetComponent<Collider>());                           // capsule -> real cylinder shape
                MeshCollider col = pipe.AddComponent<MeshCollider>();
                col.sharedMesh = pipe.GetComponent<MeshFilter>().sharedMesh;
                col.sharedMaterial = phys;
            }
        }

        // Ramps: one lane per angle, wedges with a vertical back (the car jumps off).
        for (int i = 0; i < RampAngles.Length; i++)
        {
            float height = RampRun * Mathf.Tan(RampAngles[i] * Mathf.Deg2Rad);
            string name = "Ramp_" + RampAngles[i].ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "deg";
            Mesh mesh = SaveMesh(BuildWedgeMesh(name, ObstacleLaneWidth, RampRun, height), name);
            GameObject ramp = CreateMeshObject(name, area.transform, mesh, rampMat, phys);
            ramp.transform.localPosition = new Vector3(ObstacleLaneOffset[i % ObstacleLaneOffset.Length], 0f, RampsAt);
        }
    }

    static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat, PhysicMaterial phys)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        MeshCollider col = go.AddComponent<MeshCollider>();
        col.sharedMesh = mesh;
        col.sharedMaterial = phys;
        return go;
    }

    // A box across the lane from the ground up to 'topY', centred on 'centre' (x/z) and facing 'dir'.
    static void CreateWall(string name, Transform parent, Vector3 centre, Vector3 dir, float laneWidth, float topY, Material mat, PhysicMaterial phys)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = name;
        wall.transform.SetParent(parent, false);
        wall.transform.position = new Vector3(centre.x, topY * 0.5f, centre.z);
        wall.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        wall.transform.localScale = new Vector3(laneWidth + 2f * RailThickness, topY, RailThickness);
        wall.GetComponent<Renderer>().sharedMaterial = mat;
        wall.GetComponent<Collider>().sharedMaterial = phys;
    }

    // Only the start position; the ball's other settings are left as they are.
    static void PlaceBall(PathSample tee)
    {
        GameObject ball = GameObject.Find(BallPath);
        if (ball == null)
        {
            Debug.LogWarning("'" + BallPath + "' not found - ball not placed.");
            return;
        }
        ball.transform.position = tee.pos + tee.dir * 0.6f + Vector3.up * (BallRadius + 0.002f);
    }

    static Mesh SaveMesh(Mesh mesh, string name)
    {
        string path = MeshFolder + "/" + name + ".asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
            AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }
}
