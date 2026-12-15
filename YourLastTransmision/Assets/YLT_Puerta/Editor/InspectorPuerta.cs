using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using YLT.Mochila;

namespace YLT.Puerta.Editor
{
    [CustomEditor(typeof(PuertaVR))]
    public sealed class InspectorPuerta : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var p = (PuertaVR)target;
            DrawDefaultInspector();
            EditorGUILayout.Space();
            bool izquierda = p.sentido != SentidoGiro.Horario;
            EditorGUILayout.HelpBox("Abre solo hacia la " + (izquierda ? "izquierda" : "derecha") +
                " a " + p.gradosGiro + "°. Al retroceder, la llave se detiene en 0°.",MessageType.Info);
            if (!Application.isPlaying)
            {
                var antiguo = p.PanelAnterior;
                if (antiguo && antiguo.activeSelf && GUILayout.Button("Ocultar panel antiguo en la escena"))
                {
                    Undo.RecordObject(antiguo,"Ocultar panel de la cerradura");
                    antiguo.SetActive(false);
                    if (PrefabUtility.IsPartOfPrefabInstance(antiguo))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(antiguo);
                    EditorUtility.SetDirty(antiguo);
                }
            }
            if (GUILayout.Button("Verificar montaje")) Verificar(p);
            EditorGUILayout.LabelField("Prueba sin visor",EditorStyles.boldLabel);
            if (!Application.isPlaying || !p.isActiveAndEnabled)
            {
                EditorGUILayout.HelpBox("Durante Play puedes insertar una copia de prueba y girarla por pasos. Sal de Play para reiniciar.",MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField("Estado",p.Estado+"    "+p.Grados.ToString("0.0")+"°");
            if (p.Estado == EstadoPuerta.Cerrada)
            {
                if (GUILayout.Button("Insertar llave de prueba"))
                {
                    if (!p.SimularInsercion())
                        Debug.LogWarning("YLT: comprueba la receta de la mochila y pulsa Verificar montaje fuera de Play.",p);
                }
            }
            else if (p.Estado == EstadoPuerta.Insertada)
            {
                if (p.EnTope)
                    EditorGUILayout.HelpBox("Tope en 0°. Devuelve la muñeca al centro o suelta y vuelve a agarrar.",MessageType.Warning);
                if (GUILayout.Button(p.Simulando ? "Soltar" : "Retomar en el Inspector")) p.SimularAgarre();
                using (new EditorGUI.DisabledScope(!p.Simulando))
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Izquierda 15°")) p.SimularGiro(15);
                    if (GUILayout.Button("Derecha 15°")) p.SimularGiro(-15);
                }
            }
            else EditorGUILayout.HelpBox("Para repetir la prueba, sal de Play y vuelve a entrar.",MessageType.Info);
        }

        static void Verificar(PuertaVR p)
        {
            string msg = "";
            var m = Object.FindFirstObjectByType<MochilaVR>(FindObjectsInactive.Include);
            var prefab = CrearPuerta.Resultado(m,p.idLlave);
            if (!m || !m.isActiveAndEnabled) msg += "Activa la mochila de la escena.\n";
            if (!prefab || !EditorUtility.IsPersistent(prefab) || !prefab.gameObject.activeSelf ||
                !prefab.TryGetComponent(out XRGrabInteractable g) || !g.enabled ||
                !prefab.TryGetComponent(out Rigidbody _) || !prefab.GetComponentInChildren<Collider>())
                msg += "Comprueba el ID de la llave, el prefab de resultado y el agarre de la receta.\n";
            else if (!Application.isPlaying && p.prefabPrueba != prefab)
            {
                Undo.RecordObject(p,"Vincular llave de prueba");
                p.prefabPrueba = prefab;
                EditorUtility.SetDirty(p);
            }
            if (!p.bisagra || !p.bisagra.isKinematic || !p.bisagra.GetComponent<BoxCollider>() ||
                !p.ranura || !p.bombin || !p.ranura.IsChildOf(p.bisagra.transform) ||
                p.ranura == p.bisagra.transform || p.bombin.parent != p.ranura)
                msg += "Revisa Bisagra, su Box Collider y el orden Ranura > Bombin.\n";
            if (p.ranura && (p.ranura.lossyScale-Vector3.one).sqrMagnitude > .0001f)
                msg += "Mantén las escalas a 1. Escala solo los hijos visuales.\n";
            if (p.manos == null || p.manos.Length < 2 || System.Array.Exists(p.manos,x=>!x))
                msg += "Comprueba que Manos tiene los interactores de ambos mandos.\n";
            if (Mathf.Abs(p.anguloPuerta) < 1f) msg += "El ángulo de la puerta es casi cero.\n";
            if (!p.encaje || !p.pestillo || !p.abrir || !p.fuente)
                msg += "Revisa los tres sonidos y el Audio Source de la ranura.\n";
            EditorUtility.DisplayDialog("YLT - Puerta VR",msg.Length>0 ? msg :
                "Referencias correctas. Comprueba en Play el giro de la llave y el espacio de apertura.","Aceptar");
        }
    }
}
