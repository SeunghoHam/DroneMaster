using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.AssetImporters;

namespace RiftReachRecast.Editor
{
    // File order and object names are stable to preserve local file IDs across reimports.
    [ScriptedImporter(3, "rrmap")]
    public sealed class RecastMapImporter : ScriptedImporter
    {
        public enum Detail { Low, Balanced, High }
        [Tooltip("Adjusts map LOD distances and distant shadows without changing global QualitySettings.")]
        public Detail detail = Detail.Balanced;
        [Tooltip("Disable if you place an animated or networked headquarters on BastionAnchor.")]
        public bool staticHeadquarters = true;
        [Tooltip("Disable the 13 preview drones when the gameplay spawner takes over.")]
        public bool displayDrones = false;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            using (var r = new BinaryReader(new BufferedStream(File.OpenRead(ctx.assetPath), 262144)))
            {
                new Assembly(ctx, r, this).Create();
            }
        }

        sealed class Visual
        {
            internal Mesh mesh;
            internal Material[] mats;
        }
        sealed class Part
        {
            internal string key;
            internal int kind;
            internal Bounds box;
            internal Visual[] visual;
        }
        sealed class Assembly
        {
            readonly AssetImportContext ctx;
            readonly BinaryReader r;
            readonly RecastMapImporter settings;
            readonly string rootPath;
            readonly Dictionary<string, Part> parts = new Dictionary<string, Part>();
            readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
            readonly Dictionary<string, Mesh> physics = new Dictionary<string, Mesh>();
            readonly Dictionary<string, Transform> zones = new Dictionary<string, Transform>();
            readonly List<float[]> boxes = new List<float[]>();
            internal Assembly(AssetImportContext context, BinaryReader reader, RecastMapImporter config)
            {
                ctx = context; r = reader; settings = config;
                rootPath = Path.GetDirectoryName(ctx.assetPath).Replace('\\', '/') + "/";
            }
            int Count(int maximum, int minimum = 0)
            {
                int value = r.ReadInt32();
                if (value < minimum || value > maximum) throw new InvalidDataException("Invalid record length " + value);
                return value;
            }
            string Id()
            {
                string id = r.ReadString();
                if (id.Length == 0 || id.Length > 124) throw new InvalidDataException("Invalid object key");
                return id;
            }
            Vector3 Vec() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            T Asset<T>(string relative) where T : UnityEngine.Object
            {
                string path = rootPath + relative;
                ctx.DependsOnArtifact(path);
                T obj = AssetDatabase.LoadAssetAtPath<T>(path);
                if (!obj) throw new FileNotFoundException("Missing Recast dependency. Import all files, then reimport RiftReach.rrmap",path);
                return obj;
            }
            Texture2D Tex(string name) => Asset<Texture2D>("Textures/" + name + ".png");
            void MakeMaterial(string id, string shader)
            {
                var m = new Material(Asset<Shader>("Shaders/" + shader + ".shader")) {name = "RR_" + id, enableInstancing = true};
                if (id == "Plume" || id == "Vapor")
                {
                    m.SetTexture("_MainTex",Tex("Plume"));
                    m.SetColor("_Color", id == "Plume" ? new Color(.85f,.84f,.44f,.185f) : new Color(.95f,.94f,.9f,.235f));
                    m.SetFloat("_Wind",id=="Plume" ? .64f : .88f);
                }
                else if (id == "Fissure")
                {
                    m.SetTexture("_Flow",Tex("Rock_M"));
                    m.SetColor("_Shallow",new Color(.82f,.78f,.37f,1f));
                    m.SetColor("_Deep",new Color(.49f,.52f,.16f,1f));
                }
                else
                {
                    string key = id == "Compound" ? "Alloy" : id;
                    m.SetTexture("_BaseMap",Tex(key));
                    m.SetTexture("_NormalMap",Tex(id=="Armor" ? "Normal" : key+"_N"));
                    m.SetTexture("_MaskMap",Tex(id=="Armor" ? "Surface" : key+"_M"));
                    if (id == "Rock")
                    {
                        m.EnableKeyword("_LAYER_GROUND");
                        m.SetTexture("_GritMap",Tex("Grit"));
                        m.SetTexture("_GritNormal",Tex("Grit_N"));
                        m.SetTexture("_GritMask",Tex("Grit_M"));
                    }
                    else
                    {
                        m.SetTexture("_EmissionMap",Tex(id=="Armor" ? "Signal" : "Lights"));
                        m.SetFloat("_EmissionGain",id=="Armor" ? 2.8f : 1.28f);
                    }
                }
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                materials.Add(id,m);
                ctx.AddObjectToAsset("material." + id,m);
            }

            Mesh Positions(string label)
            {
                int count = Count(1000000,3);
                var vertices = new Vector3[count];
                for (int i=0;i<count;i++) vertices[i] = Vec();
                var m = new Mesh {name=label,indexFormat=count>65534 ? IndexFormat.UInt32 : IndexFormat.UInt16};
                m.vertices = vertices;
                return m;
            }
            int[] Indices(int size)
            {
                int n = Count(6000000,3);
                if (n%3!=0) throw new InvalidDataException("Index array length");
                var a = new int[n];
                for (int i=0;i<n;i++) a[i] = Count(size-1);
                return a;
            }
            void ReadColliders()
            {
                int count=Count(256);
                for (int i=0;i<count;i++)
                {
                    string key=Id();
                    Mesh m=Positions("Collision_" + key);
                    m.SetTriangles(Indices(m.vertexCount),0,true);
                    // Recast uses non-convex mesh colliders. Keep their physics bake explicit.
                    m.SetPreBakeCollisionMesh(false, true);
                    ctx.AddObjectToAsset("physics."+key,m);
                    physics.Add(key,m);
                }
                int n=Count(256);
                for (int i=0;i<n;i++)
                {
                    var record=new float[16];
                    for (int j=0;j<16;j++) record[j]=r.ReadSingle();
                    boxes.Add(record);
                }
            }
            Visual ReadVisual(string label,bool vapor)
            {
                Mesh m=Positions(label);
                int count=m.vertexCount;
                var normals=new Vector3[count]; var uv=new Vector2[count]; var colors=new Color32[count];
                for (int i=0;i<count;i++) normals[i]=Vec();
                for (int i=0;i<count;i++) uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
                for (int i=0;i<count;i++) colors[i]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
                m.normals=normals; m.uv=uv; m.colors32=colors;
                int slots=Count(8,1);m.subMeshCount=slots;
                var array=new Material[slots];
                for (int i=0;i<slots;i++)
                {
                    array[i]=materials[Id()];
                    m.SetTriangles(Indices(count),i,false);
                }
                m.RecalculateBounds();
                if (vapor) { var bounds=m.bounds;bounds.Expand(6f);m.bounds=bounds; }
                else m.RecalculateTangents();
                ctx.AddObjectToAsset("visible."+label,m);
                return new Visual {mesh=m,mats=array};
            }
            static bool IsVapor(string name) => name=="Steam" || name=="SulfurMist";
            void ReadParts()
            {
                int count=Count(512,1);
                for (int j=0;j<count;j++)
                {
                    string id=Id();
                    var part=new Part {key=Id(),kind=Count(5)};
                    if (part.kind>=2 && part.kind<=4) part.box=new Bounds(Vec(),Vec());
                    part.visual=new Visual[Count(5,1)];
                    for (int k=0;k<part.visual.Length;k++)
                        part.visual[k]=ReadVisual(id+"_LOD"+k,IsVapor(part.key));
                    parts.Add(id,part);
                }
            }
            static Transform Child(Transform parent,string label)
            {
                var t=new GameObject(label).transform;
                t.SetParent(parent,false);
                return t;
            }
            void AttachCollider(Transform root,Part p)
            {
                if (p.kind==1)
                {
                    root.gameObject.AddComponent<MeshCollider>().sharedMesh=physics[p.key];
                }
                else if (p.kind==5)
                {
                    int id=0;
                    foreach (var b in boxes)
                    {
                        var t=Child(root,"Support_"+(id++).ToString("D2"));
                        t.localPosition=new Vector3(b[0],b[1],b[2]);
                        t.localRotation=new Quaternion(b[3],b[4],b[5],b[6]).normalized;
                        t.localScale=new Vector3(b[7],b[8],b[9]);
                        var box=t.gameObject.AddComponent<BoxCollider>();
                        box.center=new Vector3(b[10],b[11],b[12]);
                        box.size=new Vector3(b[13],b[14],b[15]);
                    }
                }
                else if (p.kind>=2)
                {
                    var box=root.gameObject.AddComponent<BoxCollider>();
                    box.center=p.box.center;box.size=p.box.size;box.isTrigger=p.kind==3;
                }
            }
            void AttachGeometry(Transform root,Part p)
            {
                string key=p.key;
                bool tile=key.StartsWith("Basin_",StringComparison.Ordinal);
                bool mesa=key.StartsWith("Mesa",StringComparison.Ordinal)||key=="Spur";
                bool minor=key=="Boulder"||key=="Talus";
                bool vapor=IsVapor(key);
                bool water=key=="Runoff"||key=="CraterPool";
                bool shadow=!(vapor||water||key=="FarRidge");
                int n=p.visual.Length;
                bool grouped=n>1;
                float bias=settings.detail==Detail.High ? .80f : settings.detail==Detail.Low ? 1.32f : 1f;
                float first=tile ? .62f : mesa ? .52f : minor ? .16f : key=="StoneFin" ? .30f : .24f;
                float second=tile ? .285f : mesa ? .22f : minor ? .047f : .078f;
                var lods=new LOD[n];
                for (int i=0;i<n;i++)
                {
                    Transform t=grouped ? Child(root,"LOD"+i) : root;
                    t.gameObject.AddComponent<MeshFilter>().sharedMesh=p.visual[i].mesh;
                    var mr=t.gameObject.AddComponent<MeshRenderer>();
                    mr.sharedMaterials=p.visual[i].mats;
                    bool cheap=i==n-1 && grouped && settings.detail!=Detail.High && (minor || key=="StoneFin" || settings.detail==Detail.Low && !tile && !mesa);
                    mr.shadowCastingMode=shadow && !cheap ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    mr.receiveShadows=shadow;
                    if (vapor || water || key=="FarRidge")
                    {
                        mr.lightProbeUsage=LightProbeUsage.Off;
                        mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
                        mr.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                    }
                    // Keep all collision-bearing objects and hazard shapes in the visual set.
                    float threshold=(i==n-1 ? (key=="Talus" ? .006f : 0f) : i==0 ? first : second)*bias;
                    lods[i]=new LOD(threshold,new Renderer[]{mr});
                }
                if (grouped)
                {
                    var group=root.gameObject.AddComponent<LODGroup>();
                    group.fadeMode=LODFadeMode.None;
                    group.SetLODs(lods); group.RecalculateBounds();
                }
            }
            internal void Create()
            {
                if (r.ReadString()!="RC06") throw new InvalidDataException("Unexpected Recast map version");
                MakeMaterial("Rock","RecastSurface");MakeMaterial("Compound","RecastSurface");MakeMaterial("Armor","RecastSurface");
                MakeMaterial("Fissure","MineralFlow");MakeMaterial("Plume","Drift");MakeMaterial("Vapor","Drift");
                ReadColliders();ReadParts();
                var world=new GameObject("RiftReachRecast");
                ctx.AddObjectToAsset("world",world);
                ctx.SetMainObject(world);
                var atmosphere = world.AddComponent<global::RiftReachRecast.RecastAtmosphere>();
                atmosphere.highDetail = settings.detail == Detail.High;
                atmosphere.localShader = Asset<Shader>("Shaders/LocalAtmosphere.shader");
                atmosphere.plume = Tex("Plume");
                int count=Count(20000,1);
                for (int i=0;i<count;i++)
                {
                    string zone=Id(),key=Id(),label=Id();
                    if (!zones.TryGetValue(zone,out Transform parent)) zones.Add(zone,parent=Child(world.transform,zone));
                    var tr=Child(parent,label);
                    tr.localPosition=Vec(); tr.localRotation=Quaternion.Euler(0f,r.ReadSingle(),0f); tr.localScale=Vec();
                    var part=parts[key];
                    if (part.kind==5)
                    {
                        if (!settings.staticHeadquarters) continue;
                        tr=Child(tr,"Bastion_Static");
                    }
                    if (part.kind==4 && !settings.displayDrones) {tr.gameObject.SetActive(false);continue;}
                    AttachGeometry(tr,part);
                    AttachCollider(tr,part);
                }
                if (r.ReadString()!="Finished" || r.BaseStream.Position!=r.BaseStream.Length)
                    throw new InvalidDataException("Incomplete Recast scene data");
                RecastSurfaceFinish.Apply(ctx, world.transform, settings.detail);
                atmosphere.BakeSurfaces();
            }
        }
    }
}

