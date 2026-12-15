using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace YLT.Mochila.Editor
{
    // Todo el blocking queda editable en la escena. Solo se generan materiales y cuatro prefabs.
    public static class CrearMochila
    {
        const string Carpeta = "Assets/YLT_Mochila/Generado";
        const string Menu = "Tools/YLT/Crear mochila y mesa de prueba";
        static Material tela, cinta, metal, ambar, azul, rojo, blanco;
        static Font fuente;

        [MenuItem(Menu, true)]
        static bool Permitido() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Menu)]
        static void Crear()
        {
            Camera cam = Camera.main;
            if (Selection.activeGameObject && Selection.activeGameObject.TryGetComponent(out Camera seleccion))
                cam = seleccion;
            if (!cam || !cam.gameObject.scene.IsValid())
            {
                EditorUtility.DisplayDialog("Mochila VR","Abre BasicScene o SampleScene de la plantilla VR y selecciona la Main Camera del XR Origin.","Vale");
                return;
            }
            if (Object.FindFirstObjectByType<MochilaVR>(FindObjectsInactive.Include))
            {
                EditorUtility.DisplayDialog("Mochila VR","Ya hay una mochila en la escena. Usa la existente.","Vale");
                return;
            }
            if (!AssetDatabase.IsValidFolder(Carpeta))
                AssetDatabase.CreateFolder("Assets/YLT_Mochila","Generado");
            fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tela = MaterialDe("Lona","273834");
            cinta = MaterialDe("Cinta","162324");
            metal = MaterialDe("Herrajes","8D9E97");
            ambar = MaterialDe("Laton","F3AB43");
            azul = MaterialDe("Azul","41BCCC");
            rojo = MaterialDe("Rojo","F86956");
            blanco = MaterialDe("Ceramica","E8DFBF");

            var a = Prefab("Mitad_A","llave_a","Aro",0);
            var b = Prefab("Mitad_B","llave_b","Dientes",1);
            var llave = Prefab("Llave_completa","llave_completa","Llave",2);
            var fusible = Prefab("Fusible","fusible","Fusible",3);
            AssetDatabase.SaveAssets();

            var raiz = Nodo("YLT - Mochila VR",null,Vector3.zero);
            var acceso = raiz.gameObject.AddComponent<AccesoMochila>();
            acceso.cabeza = cam.transform;
            acceso.manos = AccesoMochila.Detectar(cam.transform);
            var mochila = raiz.gameObject.AddComponent<MochilaVR>();
            mochila.acceso = acceso;
            mochila.recetas = new[] { new Receta { resultado = llave } };

            var yaw = Quaternion.Euler(0,cam.transform.eulerAngles.y,0);
            Vector3 ojos = cam.transform.position;
            float suelo = cam.transform.root.position.y;
            if (ojos.y < suelo + .8f) ojos.y = suelo + 1.60f;
            acceso.panel = Nodo("Panel",raiz,Vector3.zero);
            acceso.panel.SetPositionAndRotation(ojos + yaw * new Vector3(0,acceso.altura,acceso.distancia),
                                                 yaw * Quaternion.Euler(acceso.inclinacion,0,0));
            ConstruirPanel(mochila);

            var mesa = Nodo("Mesa de prueba",raiz,Vector3.zero);
            mesa.SetPositionAndRotation(new Vector3(ojos.x,suelo+.93f,ojos.z) +
                yaw * new Vector3(.43f,0,.43f), yaw);
            Cubo("Tablero",mesa,new Vector3(0,-.025f,0),new Vector3(.39f,.05f,.43f),tela,true);
            Cubo("Pie",mesa,new Vector3(0,-.49f,0),new Vector3(.20f,.88f,.28f),cinta);
            Poner(a,mesa,new Vector3(-.085f,.042f,-.076f));
            Poner(b,mesa,new Vector3(.085f,.042f,-.076f));
            Poner(fusible,mesa,new Vector3(0,.042f,.102f));

            Undo.RegisterCreatedObjectUndo(raiz.gameObject,"Crear mochila YLT");
            EditorSceneManager.MarkSceneDirty(raiz.gameObject.scene);
            Selection.activeGameObject = raiz.gameObject;
            if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
            Debug.Log("YLT: mochila creada. Interactores detectados: " + acceso.manos.Length +
                ". Durante Play, pulsa el agarre junto al hombro o usa el Inspector de Mochila VR.",raiz);
        }

        static Material MaterialDe(string nombre, string hex)
        {
            string ruta = Carpeta + "/" + nombre + ".mat";
            var previo = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (previo) return previo;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader);
            m.color = ColorDe(hex);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness",.27f);
            AssetDatabase.CreateAsset(m,ruta);
            return m;
        }

        static Color ColorDe(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex,out var c);
            return c;
        }

        static Transform Nodo(string nombre, Transform padre, Vector3 p)
        {
            var t = new GameObject(nombre).transform;
            t.SetParent(padre,false);
            t.localPosition = p;
            return t;
        }

        static void Cubo(string nombre, Transform padre, Vector3 p, Vector3 medidas,
                         Material material, bool solido = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = nombre;
            go.transform.SetParent(padre,false);
            go.transform.localPosition = p;
            go.transform.localScale = medidas;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!solido) Object.DestroyImmediate(go.GetComponent<BoxCollider>());
        }

        // Las medidas internas de los modelos de prueba se expresan en milímetros.
        static void Pieza(Transform t, string nombre, float x, float y, float w, float h,
                          float fondo, Material m)
        {
            Cubo(nombre,t,new Vector3(x,y,0)*.001f,new Vector3(w,h,fondo)*.001f,m);
        }

        static ObjetoMochila Prefab(string archivo, string id, string etiqueta, int tipo)
        {
            string ruta = Carpeta + "/" + archivo + ".prefab";
            var existente = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
            if (existente) return existente.GetComponent<ObjetoMochila>();
            var go = new GameObject(archivo);
            var vis = Nodo("Visual",go.transform,Vector3.zero);
            if (tipo == 0 || tipo == 2)
            {
                float x = tipo == 0 ? -7 : -28;
                Pieza(vis,"Aro arriba",x,15,34,8,11,ambar);
                Pieza(vis,"Aro abajo",x,-15,34,8,11,ambar);
                Pieza(vis,"Aro exterior",x-13,0,8,25,11,ambar);
                Pieza(vis,"Aro interior",x+13,0,8,25,11,ambar);
                Pieza(vis,"Union",x+23,0,15,10,11,ambar);
            }
            if (tipo == 1 || tipo == 2)
            {
                float x = tipo == 1 ? 0 : 23;
                var m = tipo == 1 ? azul : ambar;
                Pieza(vis,"Vastago",x,0,45,10,11,m);
                Pieza(vis,"Diente largo",x+17,-9,10,19,11,m);
                Pieza(vis,"Diente corto",x+1,-7,8,13,11,m);
            }
            if (tipo == 3)
            {
                Pieza(vis,"Cuerpo",0,0,46,24,24,rojo);
                Pieza(vis,"Banda",0,0,10,25,25,blanco);
                Pieza(vis,"Contacto 1",-28,0,12,27,27,metal);
                Pieza(vis,"Contacto 2",28,0,12,27,27,metal);
            }
            var caja = go.AddComponent<BoxCollider>();
            caja.size = new Vector3(tipo == 2 ? .097f : .074f,.052f,.036f);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = .09f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var grab = go.AddComponent<XRGrabInteractable>();
            grab.colliders.Add(caja);
            grab.throwOnDetach = false;
            grab.retainTransformParent = false;
            grab.useDynamicAttach = true;
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            var o = go.AddComponent<ObjetoMochila>();
            o.id = id;
            o.etiqueta = etiqueta;
            var asset = PrefabUtility.SaveAsPrefabAsset(go,ruta);
            Object.DestroyImmediate(go);
            return asset.GetComponent<ObjetoMochila>();
        }

        static void Poner(ObjetoMochila prefab, Transform mesa, Vector3 local)
        {
            var instancia = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject,mesa);
            instancia.transform.localPosition = local;
            instancia.transform.localRotation = Quaternion.identity;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instancia.transform);
        }

        static RectTransform Rect(string nombre, Transform padre, float x, float y, float w, float h)
        {
            var r = (RectTransform)new GameObject(nombre,typeof(RectTransform)).transform;
            r.SetParent(padre,false);
            r.sizeDelta = new Vector2(w,h);
            r.anchoredPosition = new Vector2(x,y);
            return r;
        }

        static Image Fondo(Transform padre, string nombre, float x, float y, float w, float h, string color)
        {
            var imagen = Rect(nombre,padre,x,y,w,h).gameObject.AddComponent<Image>();
            imagen.raycastTarget = false;
            imagen.color = ColorDe(color);
            return imagen;
        }

        static Text Texto(Transform padre, string texto, float x, float y, float w, float h,
                          int tam, string color = "F3F4E9")
        {
            var t = Rect(texto,padre,x,y,w,h).gameObject.AddComponent<Text>();
            t.font = fuente;
            t.fontSize = tam;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = ColorDe(color);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = texto;
            return t;
        }

        static void ConstruirPanel(MochilaVR bolsa)
        {
            var panel = bolsa.acceso.panel;
            var visual = Nodo("Visual",panel,Vector3.zero);
            Cubo("Lona",visual,new Vector3(0,0,.045f),new Vector3(.448f,.506f,.086f),tela);
            Cubo("Asa",visual,new Vector3(0,.286f,.02f),new Vector3(.161f,.025f,.036f),cinta);
            foreach (float lado in new[]{-1f,1f})
            {
                Cubo("Costado",visual,new Vector3(lado*.223f,0,.03f),new Vector3(.024f,.49f,.096f),cinta);
                Cubo("Sujecion",visual,new Vector3(lado*.067f,.263f,.02f),new Vector3(.027f,.059f,.036f),cinta);
                Cubo("Correa",visual,new Vector3(lado*.13f,0,.103f),new Vector3(.054f,.406f,.033f),cinta);
                Cubo("Hebilla",visual,new Vector3(lado*.222f,-.055f,-.017f),new Vector3(.025f,.044f,.017f),metal);
            }
            var ui = Rect("UI - Inventario",panel,0,0,420,490);
            var lienzo = ui.gameObject.AddComponent<Canvas>();
            lienzo.renderMode = RenderMode.WorldSpace;
            lienzo.worldCamera = bolsa.acceso.cabeza.GetComponent<Camera>();
            // Al crear el Canvas, Unity puede inicializar el RectTransform en modo pantalla.
            ui.localPosition = Vector3.zero;
            ui.localRotation = Quaternion.identity;
            ui.sizeDelta = new Vector2(420,490);
            ui.localScale = Vector3.one*.001f;
            var scaler = ui.gameObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3;
            Fondo(ui,"Interior",0,0,420,490,"142527");
            Texto(ui,"MOCHILA",-109,216,156,36,23);
            bolsa.contador = Texto(ui,"0 / 6",146,216,100,34,21,"A9ECD8");
            Fondo(ui,"Division",0,-50,384,2,"936732");
            Fondo(ui,"Titulo inferior",0,-54,140,26,"142527");
            Texto(ui,"FUSIÓN",0,-53,133,26,18,"F6C27C");
            Texto(ui,"+",0,-138,25,32,28,"F6C27C");
            bolsa.estado = Texto(ui,"Junta dos piezas aquí",0,-220,406,29,17);
            var anclas = Nodo("Anclas",panel,Vector3.zero);
            bolsa.ranuras = new Ranura[8];
            for (int i=0; i<8; ++i)
            {
                bool superior = i < 6;
                float x = superior ? (i%3-1)*132 : (i==6 ? -87 : 87);
                float y = superior ? (i<3 ? 134 : 18) : -139;
                float w = superior ? 120 : 142;
                string titulo = superior ? "0"+(i+1) : "Pieza "+(i-5);
                var borde = Fondo(ui,"Ranura "+titulo,x,y,w,106,superior ? "637D85":"E2A855");
                Fondo(borde.transform,"Forro",0,0,w-6,100,superior ? "22383B":"392F25");
                var texto = Texto(borde.transform,titulo,0,-34,w-8,24,17);
                var ancla = Nodo(titulo,anclas,new Vector3(x,y+8,-33)*.001f);
                bolsa.ranuras[i] = new Ranura { ancla=ancla, borde=borde, titulo=texto };
            }
        }
    }
}
