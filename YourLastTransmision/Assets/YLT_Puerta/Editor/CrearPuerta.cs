using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using YLT.Mochila;
using Object = UnityEngine.Object;

namespace YLT.Puerta.Editor
{
    public static class CrearPuerta
    {
        const string Menu = "Tools/YLT/Crear puerta con cerradura";
        const string Base = "Assets/YLT_Puerta";
        const string Destino = Base + "/Generado";

        [MenuItem(Menu,true)]
        static bool Permitido() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        static void Crear()
        {
            var bolsa = Object.FindFirstObjectByType<MochilaVR>(FindObjectsInactive.Include);
            if (!bolsa || !bolsa.acceso || !bolsa.acceso.cabeza)
            {
                EditorUtility.DisplayDialog("Puerta VR","Abre la escena que contiene YLT - Mochila VR y comprueba su referencia Cabeza.","Aceptar");
                return;
            }
            if (Object.FindFirstObjectByType<PuertaVR>(FindObjectsInactive.Include))
            {
                EditorUtility.DisplayDialog("Puerta VR","La escena ya tiene una puerta YLT. Selecciona la existente para cambiar sus ajustes.","Aceptar");
                return;
            }
            var cam = bolsa.acceso.cabeza;
            var yaw = Quaternion.Euler(0,cam.eulerAngles.y,0);
            var raiz = Nodo("YLT - Puerta VR",null,Vector3.zero);
            raiz.SetPositionAndRotation(new Vector3(cam.position.x,cam.root.position.y,cam.position.z) +
                yaw*new Vector3(-.34f,0,1.6f),yaw);
            var puerta = raiz.gameObject.AddComponent<PuertaVR>();
            puerta.manos = bolsa.acceso.manos != null && bolsa.acceso.manos.Length > 0
                ? bolsa.acceso.manos : AccesoMochila.Detectar(cam);
            puerta.prefabPrueba = Resultado(bolsa,puerta.idLlave);

            if (!AssetDatabase.IsValidFolder(Destino)) AssetDatabase.CreateFolder(Base,"Generado");
            var marco = MaterialDe("Marco","243536");
            var chapa = MaterialDe("Hoja","395757");
            var rebaje = MaterialDe("Panel","304848");
            var canto = MaterialDe("Refuerzo","537170");
            var metal = MaterialDe("Metal","9BAFA6");
            var oscuras = MaterialDe("Ranura","10191C");
            var laton = MaterialDe("Laton","E7A449");

            var fijo = Nodo("Marco fijo",raiz,Vector3.zero);
            foreach (float lado in new[]{-1f,1f})
            {
                Cubo(fijo,"Jamba",lado*.546f,1.05f,0,.08f,2.1f,.14f,marco,true);
                Cubo(fijo,"Moldura",lado*.56f,1.05f,-.076f,.019f,2.1f,.012f,canto);
            }
            Cubo(fijo,"Dintel",0,2.15f,0,1.172f,.10f,.14f,marco,true);
            Cubo(fijo,"Listón",0,2.163f,-.075f,1.136f,.018f,.012f,canto);

            var eje = Nodo("Bisagra",raiz,new Vector3(-.47f,0,0));
            var rb = eje.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var col = eje.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(.47f,1.05f,0);
            col.size = new Vector3(.94f,2.08f,.05f);
            puerta.bisagra = rb;
            var visual = Nodo("Visual hoja",eje,Vector3.zero);
            Cubo(visual,"Hoja",.47f,1.05f,0,.94f,2.08f,.05f,chapa);
            foreach (float y in new[]{.245f,1.05f,1.845f})
                Cubo(visual,"Pernio",.008f,y,.002f,.041f,.134f,.067f,metal);
            foreach (float lado in new[]{-1f,1f})
            {
                foreach (float x in new[]{.059f,.881f})
                    Cubo(visual,"Montante",x,1.05f,lado*.029f,.056f,2.03f,.008f,canto);
                foreach (float y in new[]{.098f,.86f,1.995f})
                    Cubo(visual,"Travesaño",.47f,y,lado*.029f,.766f,.058f,.008f,canto);
                Cubo(visual,"Panel inferior",.47f,.48f,lado*.027f,.7f,.63f,.004f,rebaje);
                Cubo(visual,"Panel superior",.47f,1.426f,lado*.027f,.7f,1.0f,.004f,rebaje);
            }
            const float xC = .792f, yC = 1.105f;
            var placa = Nodo("Placa fija",eje,new Vector3(xC,yC,0));
            Cubo(placa,"Escudo",0,0,-.041f,.138f,.216f,.024f,marco);
            Cubo(placa,"Latón",0,0,-.056f,.092f,.098f,.009f,laton);
            Cubo(placa,"Alojamiento",0,0,-.062f,.077f,.081f,.006f,oscuras);
            foreach (float y in new[]{-.086f,.086f})
                foreach (float x in new[]{-.049f,.049f})
                    Cubo(placa,"Tornillo",x,y,-.055f,.009f,.009f,.005f,metal);

            // +Z entra en la puerta. El bombín rota y la ranura permanece fija.
            puerta.ranura = Nodo("Ranura",eje,new Vector3(xC,yC,-.077f));
            var rotor = Nodo("Bombin",puerta.ranura,Vector3.zero);
            puerta.bombin = rotor;
            var tapa = Nodo("Visual bombin",rotor,Vector3.zero);
            Cubo(tapa,"Núcleo",0,0,.006f,.052f,.052f,.012f,metal);
            Cubo(tapa,"Boca",0,0,-.001f,.014f,.039f,.002f,oscuras);
            Cubo(tapa,"Índice",0,.028f,-.002f,.006f,.012f,.004f,laton);
            puerta.fuente = puerta.ranura.gameObject.AddComponent<AudioSource>();
            puerta.fuente.playOnAwake = false;
            puerta.fuente.spatialBlend = 1f;
            puerta.fuente.dopplerLevel = 0;
            puerta.fuente.rolloffMode = AudioRolloffMode.Linear;
            puerta.fuente.minDistance = .7f;
            puerta.fuente.maxDistance = 6f;
            puerta.encaje = Clip("Encaje");
            puerta.pestillo = Clip("Pestillo");
            puerta.abrir = Clip("Bisagra");

            AssetDatabase.SaveAssets();
            Undo.RegisterCreatedObjectUndo(raiz.gameObject,"Crear puerta VR");
            EditorSceneManager.MarkSceneDirty(raiz.gameObject.scene);
            Selection.activeGameObject = raiz.gameObject;
            if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
            Debug.Log("YLT: puerta creada. Ajusta la raíz al hueco de tu escena y pulsa Verificar montaje.",puerta);
        }

        static AudioClip Clip(string nombre) => AssetDatabase.LoadAssetAtPath<AudioClip>(Base+"/Audio/"+nombre+".wav");

        internal static ObjetoMochila Resultado(MochilaVR bolsa,string id)
        {
            if (bolsa && bolsa.recetas != null)
                foreach (var r in bolsa.recetas)
                    if (r != null && r.resultado && GiroCerradura.EsLaLlave(r.resultado.id,id))
                        return r.resultado;
            return null;
        }

        static Transform Nodo(string n,Transform padre,Vector3 p)
        {
            var t = new GameObject(n).transform;
            t.SetParent(padre,false);
            t.localPosition = p;
            return t;
        }

        static Material MaterialDe(string nombre,string hex)
        {
            string ruta = Destino+"/"+nombre+".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m) return m;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(shader);
            ColorUtility.TryParseHtmlString("#"+hex,out var c);
            m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness",.27f);
            AssetDatabase.CreateAsset(m,ruta);
            return m;
        }

        static void Cubo(Transform padre,string n,float x,float y,float z,float w,float h,float d,Material m,bool solido=false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = n;
            go.transform.SetParent(padre,false);
            go.transform.localPosition = new Vector3(x,y,z);
            go.transform.localScale = new Vector3(w,h,d);
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            if (!solido) Object.DestroyImmediate(go.GetComponent<BoxCollider>());
        }
    }
}
