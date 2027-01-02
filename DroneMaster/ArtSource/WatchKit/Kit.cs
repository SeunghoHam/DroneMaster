using UnityEngine;
using UnityEditor;
using System.Linq;
using System.IO;
public static class Kit {
 const string D="Assets/WatchKit/";
 public static void Bake(){
 var shader=Shader.Find("Universal Render Pipeline/Lit");
 Directory.CreateDirectory(D+"Prefabs");Directory.CreateDirectory(D+"Materials");AssetDatabase.Refresh();
 foreach(var line in "Obsidian 222733 48 68,Titanium 626C80 76 71,Carbon 303845 38 65,Signal FF6309 22 75,Steel adb6c6 88 76,Rubber 10141b 5 52,Copper ca642e 82 77,Optics 105174 55 90,Iris 040d19 32 92".Split(',')){
 var t=line.Split(' ');var m=new Material(shader);
 ColorUtility.TryParseHtmlString("#"+t[1],out var color);
 if(t[0]=="Carbon"||t[0]=="Titanium"){m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(D+t[0]+".png"));color=Color.white;}
 m.SetColor("_BaseColor",color);m.SetFloat("_Metallic",int.Parse(t[2])*.01f);m.SetFloat("_Smoothness",int.Parse(t[3])*.01f);
 AssetDatabase.CreateAsset(m,D+"Materials/WK_"+t[0]+".mat");}
 foreach(var path in Directory.GetFiles(D,"*.fbx")){
 var go=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));go.name=Path.GetFileNameWithoutExtension(path);
 foreach(var tr in go.GetComponentsInChildren<Transform>()){
 tr.name=tr.name.Split('.')[0];
 if(tr.name.StartsWith("Motor_"))tr.name=tr.name.Substring(0,7)+(tr.localPosition.x<0?"L":"R");
 Debug.Log("KIT "+go.name+" "+tr.name+" "+tr.localPosition.ToString("F4")+" "+tr.localEulerAngles+" "+tr.localScale);}
 foreach(var r in go.GetComponentsInChildren<Renderer>()){
 Debug.Log("SIZE "+go.name+" "+r.bounds.size.ToString("F4"));
 r.sharedMaterials=r.sharedMaterials.Select(m=>AssetDatabase.LoadAssetAtPath<Material>(D+"Materials/"+m.name+".mat")).ToArray();
 if(r.sharedMaterials.Any(m=>!m))throw new System.Exception("material");}
 PrefabUtility.SaveAsPrefabAsset(go,D+"Prefabs/"+go.name+".prefab");Object.DestroyImmediate(go);}
 foreach(var grade in "CBAS"){
 var assembly=new GameObject("Watch_"+grade);
 GameObject Part(string name, Transform parent){
 var obj=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(D+"Prefabs/"+name+".prefab"),parent);
 obj.transform.localPosition=Vector3.zero;obj.transform.localRotation=Quaternion.identity;
 return obj;}
 var frame=Part("Frame_"+grade,assembly.transform);
 foreach(var t in frame.GetComponentsInChildren<Transform>()){
 string part=t.name.StartsWith("Motor_")?"Engine":t.name.EndsWith("Mount")?t.name.Replace("Mount",""):null;
 if(part==null)continue;
 var item=Part(part+"_"+grade,t);
 if(part=="Engine")item.transform.localRotation=Quaternion.Euler(0,t.localPosition.x*t.localPosition.z>0?38:-38,0);
 }
 if(assembly.GetComponentsInChildren<Renderer>().Length<12)throw new System.Exception("assembly");
 PrefabUtility.SaveAsPrefabAsset(assembly,D+"Watch_"+grade+".prefab");Object.DestroyImmediate(assembly);
}
AssetDatabase.SaveAssets();Debug.Log("KIT DONE");}
}
