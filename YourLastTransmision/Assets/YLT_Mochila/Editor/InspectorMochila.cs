using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace YLT.Mochila.Editor
{
    [CustomEditor(typeof(MochilaVR))]
    public sealed class InspectorMochila : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var m = (MochilaVR)target;
            EditorGUILayout.Space();
            if (GUILayout.Button("Verificar montaje")) Verificar(m);
            EditorGUILayout.LabelField("Prueba sin visor", EditorStyles.boldLabel);
            if (!Application.isPlaying || MochilaVR.Actual != m)
            {
                EditorGUILayout.HelpBox("Pulsa Play y selecciona esta raíz para probar la mochila con botones.",MessageType.Info);
                return;
            }
            var a = m.acceso;
            if (!a || !a.isActiveAndEnabled || !a.panel) return;
            EditorGUILayout.LabelField("Estado",a.Estado == EstadoMochila.EnMano ? "En mano" : a.Estado.ToString());
            EditorGUILayout.LabelField("Escuchar sonidos",EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Abrir")) a.ProbarSonido(a.cremallera);
                if (GUILayout.Button("Fijar")) a.ProbarSonido(a.fijar);
                if (GUILayout.Button("Asa")) a.ProbarSonido(a.levantar);
                if (GUILayout.Button("Guardar")) a.ProbarSonido(a.guardar);
            }
            if (GUILayout.Button("Abrir / centrar delante")) m.acceso.Abrir();
            if (GUILayout.Button("Cerrar")) m.acceso.Cerrar();
            if (!m.acceso.Abierta) return;
            EditorGUILayout.HelpBox("Arriba guarda en el primer hueco libre. Izq. y Der. colocan una pieza en la zona de fusión. Sacar la deja caer delante.", MessageType.None);
            // Solo se muestran objetos activos de la escena, nunca los prefabs del proyecto.
            foreach (var o in Object.FindObjectsByType<ObjetoMochila>(FindObjectsSortMode.None))
            {
                if (!o || !o.isActiveAndEnabled) continue;
                int libre = -1, lugar = -1;
                for (int i = 0; i < 8; ++i)
                {
                    if (m.Contenido(i) == o) lugar = i;
                    if (libre < 0 && i < 6 && !m.Contenido(i)) libre = i;
                }
                string sitio = lugar < 0 ? "mundo" : lugar == 6 ? "izq." : lugar == 7 ? "der." : (lugar+1).ToString();
                EditorGUILayout.LabelField(o.etiqueta + "  (" + sitio + ")");
                using (new EditorGUI.DisabledScope(o.GetComponent<XRGrabInteractable>().isSelected))
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(libre < 0 || (lugar>=0 && lugar<6)))
                        if (GUILayout.Button("Arriba")) m.ProbarColocacion(o,libre);
                    using (new EditorGUI.DisabledScope(m.Contenido(6) != null))
                        if (GUILayout.Button("Izq.")) m.ProbarColocacion(o,6);
                    using (new EditorGUI.DisabledScope(m.Contenido(7) != null))
                        if (GUILayout.Button("Der.")) m.ProbarColocacion(o,7);
                    using (new EditorGUI.DisabledScope(lugar < 0))
                        if (GUILayout.Button("Sacar"))
                        {
                            var p = m.acceso.panel;
                            m.ProbarExtraccion(o,new Pose(p.TransformPoint(0,-.09f,-.19f),p.rotation));
                        }
                }
            }
        }

        static void Verificar(MochilaVR m)
        {
            var a = m.acceso;
            string errores = "";
            if (!a || !a.cabeza || !a.panel || !m.estado || !m.contador)
                errores += "Revisa las referencias de cabeza, panel y textos.\n";
            if (!a || a.manos == null || a.manos.Length < 2 || System.Array.Exists(a.manos, h => !h))
                errores += "Revisa los Near-Far Interactors de ambas manos.\n";
            if (a)
            {
                if ((!a.cremallera && !Resources.Load<AudioClip>("YLT_Mochila/Abrir")) ||
                    (!a.levantar && !Resources.Load<AudioClip>("YLT_Mochila/Asa")) ||
                    (!a.fijar && !Resources.Load<AudioClip>("YLT_Mochila/Fijar")) ||
                    (!a.guardar && !Resources.Load<AudioClip>("YLT_Mochila/Guardar")))
                    errores += "Faltan WAV en Resources/YLT_Mochila o clips en Acceso Mochila.\n";
                if (a.toleranciaAsa.x <= 0 || a.toleranciaAsa.y <= 0 || a.toleranciaAsa.z <= 0)
                    errores += "Los tres valores de Tolerancia Asa deben ser positivos.\n";
            }
            if (m.ranuras == null || m.ranuras.Length != 8)
                errores += "Se necesitan seis huecos y dos entradas.\n";
            else if (a && a.panel)
            {
                for (int i=0; i<8; ++i)
                {
                    var r = m.ranuras[i];
                    if (r == null || !r.ancla || !r.titulo || !r.borde)
                    {
                        errores += "Faltan referencias en el índice " + i + ".\n";
                        continue;
                    }
                    var p = a.panel.InverseTransformPoint(r.ancla.position);
                    if (ReglasMochila.Destino(p.x,p.y,p.z) != i)
                        errores += "El ancla " + i + " ha salido de su zona.\n";
                }
            }
            if (m.recetas == null || m.recetas.Length == 0) errores += "Añade una receta.\n";
            else foreach (var r in m.recetas)
            {
                if (r == null || string.IsNullOrWhiteSpace(r.primero) ||
                    string.IsNullOrWhiteSpace(r.segundo) || !r.resultado ||
                    !EditorUtility.IsPersistent(r.resultado) || !r.resultado.gameObject.activeSelf ||
                    !r.resultado.GetComponentInChildren<Collider>() || !r.resultado.GetComponent<XRGrabInteractable>())
                    errores += "Revisa los dos ID y el prefab de resultado.\n";
            }
            EditorUtility.DisplayDialog("YLT - Verificar montaje", errores.Length > 0 ? errores :
                "Referencias y anclas correctas. Prueba las dos manos y el gesto del hombro en Play.", "Aceptar");
        }
    }
}
