using System.Linq;
using NullSpace.Playtests;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace NullSpace.EditorTools
{
    internal sealed class ParadoxHeadgateWheel : IProcessSceneWithReport
    {
        const string Name = "Overflow headgate wheel";
        public int callbackOrder => 0;

        // Strip only the build pipeline's scene copy. Rebuilding a first-play package must not edit the working scene.
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || scene.path != ParadoxCampaignScene.Path || !OperaChapterReviewBuild.IsFirstPlayBuild) return;
            var wheel = scene.GetRootGameObjects().FirstOrDefault(go => go.name == Name);
            if (wheel) Object.DestroyImmediate(wheel);
        }

        internal static void Place(Scene scene, Material bronze, Material iron, Material glass)
        {
            if (OperaChapterReviewBuild.IsFirstPlayBuild || scene.GetRootGameObjects().Any(go => go.name == Name)) return;
            var wheel = new GameObject(Name);
            SceneManager.MoveGameObjectToScene(wheel, scene);
            wheel.transform.position = ParadoxStreetArrival.HeadgateWheel;
            wheel.transform.rotation = Quaternion.Euler(0,80,0);

            var rim = new Mesh { name = "Cast bronze wheel rim" };
            const int sectors = 40, section = 8;
            var positions = new Vector3[sectors*section];
            var normals = new Vector3[positions.Length];
            var uv = new Vector2[positions.Length];
            var triangles = new int[positions.Length*6];
            for (int i = 0; i < sectors; i++)
            {
                float angle = 2*Mathf.PI*i/sectors;
                var radial = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                for (int j = 0; j < section; j++)
                {
                    float theta = 2*Mathf.PI*j/section;
                    int k = i*section+j;
                    normals[k] = radial*Mathf.Cos(theta) + Vector3.forward*Mathf.Sin(theta);
                    positions[k] = radial*.83f + normals[k]*.065f;
                    uv[k] = new Vector2(.5f + positions[k].x*.5f,.5f + positions[k].y*.5f);
                    int next = ((i+1)%sectors)*section, around = (j+1)%section;
                    int t = 6*k;
                    triangles[t] = k; triangles[t+1] = next+j; triangles[t+2] = next+around;
                    triangles[t+3] = k; triangles[t+4] = next+around; triangles[t+5] = i*section+around;
                }
            }
            rim.vertices = positions;
            rim.normals = normals;
            rim.uv = uv;
            rim.triangles = triangles;
            rim.RecalculateBounds();
            wheel.AddComponent<MeshFilter>().sharedMesh = rim;
            wheel.AddComponent<MeshRenderer>().sharedMaterial = bronze;

            Part("Rack housing",new Vector3(0,-.67f,.19f),new Vector3(.24f,1.4f,.22f),iron,Quaternion.identity);
            Part("Axle",Vector3.zero,new Vector3(.23f,.23f,.49f),bronze,Quaternion.identity);
            for (int i = 0; i < 3; i++)
                Part("Spoke",Vector3.zero,new Vector3(.068f,1.62f,.075f),bronze,Quaternion.Euler(0,0,30+i*60));
            Part("Winding handle",new Vector3(.72f,.415f,-.13f),new Vector3(.13f,.13f,.32f),iron,Quaternion.identity);

            Part("Lamp standard",new Vector3(-.96f,-.02f,.06f),new Vector3(.067f,2.25f,.067f),iron,Quaternion.identity);
            Part("Lamp arm",new Vector3(-.79f,1.09f,.06f),new Vector3(.38f,.065f,.09f),iron,Quaternion.identity);
            Part("Lamp cap",new Vector3(-.63f,1.03f,.06f),new Vector3(.21f,.064f,.21f),iron,Quaternion.identity);
            Part("Opal lamp",new Vector3(-.63f,.91f,.06f),new Vector3(.13f,.17f,.13f),glass,Quaternion.identity);
            var socket = new GameObject("Wheel work light");
            socket.transform.SetParent(wheel.transform,false);
            socket.transform.localPosition = new Vector3(-.63f,.86f,-.12f);
            var light = socket.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 3.6f;
            light.intensity = 5f;
            light.shadows = LightShadows.None;
            light.color = new Color(1f,.79f,.54f);

            void Part(string label, Vector3 at, Vector3 size, Material material, Quaternion rotation)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.name = label;
                go.transform.SetParent(wheel.transform,false);
                go.transform.localPosition = at;
                go.transform.localRotation = rotation;
                go.transform.localScale = size;
                go.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }
    }
}
