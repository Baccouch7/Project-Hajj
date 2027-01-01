using System;
using System.Collections.Generic;
using UnityEngine;

namespace HajjVR.XR
{
    /// <summary>
    /// Gere le systeme de nettoyage autour de la Kaaba :
    /// - Compte les dechets ramasses (PickedUpCount) et jetes dans la poubelle (DisposedCount).
    /// - Affiche un compteur clair a l'ecran (compatible mode VR / Simulateur PC).
    /// - Offre des boutons de test a la souris (deplacement + ramasser le plus proche + jeter).
    /// </summary>
    public sealed class GarbageCleanupManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GarbageItem[] garbageItems = Array.Empty<GarbageItem>();
        [SerializeField] private GarbageBinReceiver garbageBin;
        [SerializeField] private XRModeManager modeManager;

        [Header("Interface & Test Souris")]
        [SerializeField] private bool showHud = true;
        [SerializeField, Min(0.5f)] private float moveSpeed = 3.5f;
        [SerializeField, Min(15f)] private float turnSpeed = 75f;

        private readonly List<GarbageItem> _trackedItems = new List<GarbageItem>();
        private HajjTawafDemo _tawafDemo;
        private bool _completionAnnounced;

        public int TotalCount => _trackedItems.Count;
        public int PickedUpCount { get; private set; }
        public int DisposedCount { get; private set; }
        public bool IsAllClean => TotalCount > 0 && DisposedCount >= TotalCount;

        public event Action<int, int, int> CountsChanged;

        public void Configure(GarbageItem[] items, GarbageBinReceiver bin)
        {
            garbageItems = items ?? Array.Empty<GarbageItem>();
            garbageBin = bin;
        }

        private void Awake()
        {
            _tawafDemo = FindAnyObjectByType<HajjTawafDemo>();
            if (modeManager == null)
            {
                modeManager = FindAnyObjectByType<XRModeManager>();
            }

            if (garbageBin == null)
            {
                garbageBin = FindAnyObjectByType<GarbageBinReceiver>();
            }

            _trackedItems.Clear();
            if (garbageItems != null && garbageItems.Length > 0)
            {
                _trackedItems.AddRange(garbageItems);
            }
            else
            {
                _trackedItems.AddRange(FindObjectsByType<GarbageItem>(FindObjectsInactive.Include));
            }
        }

        private void OnEnable()
        {
            for (int i = 0; i < _trackedItems.Count; i++)
            {
                GarbageItem item = _trackedItems[i];
                if (item == null)
                {
                    continue;
                }

                item.PickedUp += HandleItemPickedUp;
                item.Disposed += HandleItemDisposed;
            }

            RecalculateCounts();
        }

        private void OnDisable()
        {
            for (int i = 0; i < _trackedItems.Count; i++)
            {
                GarbageItem item = _trackedItems[i];
                if (item == null)
                {
                    continue;
                }

                item.PickedUp -= HandleItemPickedUp;
                item.Disposed -= HandleItemDisposed;
            }
        }

        public void NotifyItemDisposed(GarbageItem item)
        {
            RecalculateCounts();
        }

        public void ResetAllGarbage()
        {
            _completionAnnounced = false;
            for (int i = 0; i < _trackedItems.Count; i++)
            {
                if (_trackedItems[i] != null)
                {
                    _trackedItems[i].ResetToHome();
                }
            }

            RecalculateCounts();
        }

        private void HandleItemPickedUp(GarbageItem item)
        {
            RecalculateCounts();
        }

        private void HandleItemDisposed(GarbageItem item)
        {
            RecalculateCounts();
        }

        private void RecalculateCounts()
        {
            int picked = 0;
            int disposed = 0;
            for (int i = 0; i < _trackedItems.Count; i++)
            {
                GarbageItem item = _trackedItems[i];
                if (item == null)
                {
                    continue;
                }

                if (item.IsPickedUp)
                {
                    picked++;
                }

                if (item.IsDisposed)
                {
                    disposed++;
                }
            }

            PickedUpCount = picked;
            DisposedCount = disposed;
            CountsChanged?.Invoke(PickedUpCount, DisposedCount, TotalCount);

            if (!_completionAnnounced && TotalCount > 0 && DisposedCount >= TotalCount)
            {
                _completionAnnounced = true;
                Debug.Log($"[Nettoyage] Bravo ! Tous les déchets ({DisposedCount}/{TotalCount}) ont été jetés dans la poubelle.", this);
                _tawafDemo?.ShowDialogueLine("ما شاء الله! تم جمع كل النفايات ورميها في سلة المهملات.");
            }
        }

        private void OnGUI()
        {
            if (!showHud)
            {
                return;
            }

            // Compteur bien visible en haut a droite
            const float counterW = 260f;
            const float counterH = 104f;
            Rect counterRect = new Rect(Screen.width - counterW - 14f, 14f, counterW, counterH);
            GUI.Box(counterRect, "Nettoyage autour de la Kaaba");

            float cx = counterRect.x + 12f;
            float cw = counterW - 24f;
            float cy = counterRect.y + 26f;

            GUIStyle bigStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };

            GUI.Label(new Rect(cx, cy, cw, 24f), $"Déchets ramassés : {PickedUpCount} / {TotalCount}", bigStyle);
            cy += 24f;
            GUI.Label(new Rect(cx, cy, cw, 22f), $"Jetés à la poubelle : {DisposedCount} / {TotalCount}");
            cy += 24f;

            if (IsAllClean)
            {
                GUI.Label(new Rect(cx, cy, cw, 22f), "Bravo ! La cour est propre !");
            }
            else
            {
                GUI.Label(new Rect(cx, cy, cw, 22f), "Ramassez et jetez dans la poubelle.");
            }

            // Panneau de test souris compact en bas a droite (deplacement naturel + rotation sur place)
            const float ctrlW = 256f;
            const float ctrlH = 224f;
            Rect ctrlRect = new Rect(Screen.width - ctrlW - 14f, Screen.height - ctrlH - 14f, ctrlW, ctrlH);
            GUI.Box(ctrlRect, "Simulation Joueur (Souris)");

            float x = ctrlRect.x + 12f;
            float w = ctrlW - 24f;
            float y = ctrlRect.y + 24f;

            if (GUI.Button(new Rect(x, y, w, 24f), "Ramasser le déchet le plus proche"))
            {
                PickUpNearestGarbage();
            }

            y += 28f;
            if (GUI.Button(new Rect(x, y, w, 24f), "Jeter dans la poubelle"))
            {
                DisposeNearestPickedItem();
            }

            y += 28f;
            if (GUI.Button(new Rect(x, y, w, 22f), "Réinitialiser les déchets"))
            {
                ResetAllGarbage();
            }

            y += 26f;
            GUI.Label(new Rect(x, y, w, 18f), "Clic droit + glisser : regarder autour");
            y += 18f;

            float halfW = (w - 6f) * 0.5f;
            float thirdW = (w - 8f) / 3f;

            // Ligne 1 : Avancer / Reculer
            if (GUI.RepeatButton(new Rect(x + thirdW + 4f, y, thirdW, 24f), "▲ Avancer"))
            {
                MovePlayer(1f, 0f);
            }

            y += 26f;
            // Ligne 2 : Strafe Gauche / Reculer / Strafe Droite
            if (GUI.RepeatButton(new Rect(x, y, thirdW, 24f), "◄ Gauche"))
            {
                MovePlayer(0f, -1f);
            }

            if (GUI.RepeatButton(new Rect(x + thirdW + 4f, y, thirdW, 24f), "▼ Reculer"))
            {
                MovePlayer(-1f, 0f);
            }

            if (GUI.RepeatButton(new Rect(x + (thirdW + 4f) * 2f, y, thirdW, 24f), "► Droite"))
            {
                MovePlayer(0f, 1f);
            }

            y += 28f;
            // Ligne 3 : Rotation pure sur place (sans avancer)
            if (GUI.RepeatButton(new Rect(x, y, halfW, 24f), "↺ Tourner G"))
            {
                TurnPlayerInPlace(-1f);
            }

            if (GUI.RepeatButton(new Rect(x + halfW + 6f, y, halfW, 24f), "↻ Tourner D"))
            {
                TurnPlayerInPlace(1f);
            }
        }

        private void Update()
        {
            // Rotation fluide a la souris (clic droit maintenu) sans deplacer le joueur
            if (UnityEngine.InputSystem.Mouse.current != null &&
                UnityEngine.InputSystem.Mouse.current.rightButton.isPressed)
            {
                float deltaX = UnityEngine.InputSystem.Mouse.current.delta.ReadValue().x;
                if (Mathf.Abs(deltaX) > 0.01f)
                {
                    TurnPlayerInPlaceByAngle(deltaX * 0.22f);
                }
            }
        }

        private void PickUpNearestGarbage()
        {
            Transform player = ResolvePlayerRoot();
            Vector3 refPos = player != null ? player.position : Vector3.zero;
            GarbageItem nearest = null;
            float bestSqr = float.MaxValue;

            for (int i = 0; i < _trackedItems.Count; i++)
            {
                GarbageItem item = _trackedItems[i];
                if (item == null || item.IsDisposed || item.IsPickedUp)
                {
                    continue;
                }

                float d = (item.transform.position - refPos).sqrMagnitude;
                if (d < bestSqr)
                {
                    bestSqr = d;
                    nearest = item;
                }
            }

            if (nearest != null)
            {
                nearest.MarkPickedUp();
                if (garbageBin != null)
                {
                    // Place le sac pres de la poubelle pour visualiser le transport
                    nearest.transform.position = garbageBin.transform.position + Vector3.up * 1.15f;
                }
            }
        }

        private void DisposeNearestPickedItem()
        {
            for (int i = 0; i < _trackedItems.Count; i++)
            {
                GarbageItem item = _trackedItems[i];
                if (item != null && item.IsPickedUp && !item.IsDisposed)
                {
                    item.MarkDisposed();
                    return;
                }
            }

            // Si aucun n'est encore marque ramasse, ramasse et jette le premier disponible
            for (int i = 0; i < _trackedItems.Count; i++)
            {
                GarbageItem item = _trackedItems[i];
                if (item != null && !item.IsDisposed)
                {
                    item.MarkDisposed();
                    return;
                }
            }
        }

        private Transform ResolvePlayerRoot()
        {
            if (modeManager != null && modeManager.IsVrMode && modeManager.XrOrigin != null)
            {
                return modeManager.XrOrigin.transform;
            }

            HajjGuideManager guide = FindAnyObjectByType<HajjGuideManager>();
            return guide != null ? guide.transform : null;
        }

        private void MovePlayer(float forwardSign, float strafeSign)
        {
            Transform rig = ResolvePlayerRoot();
            if (rig == null)
            {
                return;
            }

            Camera cam = Camera.main;
            Vector3 fwd = cam != null ? cam.transform.forward : rig.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f)
            {
                fwd = rig.forward;
                fwd.y = 0f;
            }

            if (fwd.sqrMagnitude < 0.001f)
            {
                fwd = Vector3.forward;
            }

            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            Vector3 dir = fwd * forwardSign + right * strafeSign;
            if (dir.sqrMagnitude > 1f)
            {
                dir.Normalize();
            }

            Vector3 displacement = dir * (moveSpeed * Time.deltaTime);

            CharacterController cc = rig.GetComponent<CharacterController>();
            if (cc != null && cc.enabled)
            {
                // Aligne le cylindre de collision sur la position reelle de la tete/camera dans le rig
                if (cam != null)
                {
                    Vector3 headLocal = rig.InverseTransformPoint(cam.transform.position);
                    cc.center = new Vector3(headLocal.x, cc.height * 0.5f, headLocal.z);
                }

                cc.Move(displacement);
            }
            else
            {
                rig.position += displacement;
            }
        }

        private void TurnPlayerInPlace(float direction)
        {
            TurnPlayerInPlaceByAngle(direction * turnSpeed * Time.deltaTime);
        }

        private void TurnPlayerInPlaceByAngle(float angleDegrees)
        {
            Transform rig = ResolvePlayerRoot();
            if (rig == null)
            {
                return;
            }

            // Pivoter autour de la position reelle de la camera (et non du rig) pour ne jamais avancer/deriver
            Camera cam = Camera.main;
            Vector3 pivot = cam != null ? cam.transform.position : rig.position;
            rig.RotateAround(pivot, Vector3.up, angleDegrees);
        }
    }
}
