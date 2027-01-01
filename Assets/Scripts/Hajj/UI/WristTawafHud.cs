using Hajj.Tawaf;
using HajjVR.XR;
using UnityEngine;
using UnityEngine.UI;

namespace Hajj.UI
{
    /// <summary>
    /// HUD compact attache au poignet VR (AA3.C5 / AA6.C1) affichant le compteur de Tawaf
    /// et la progression de l'atelier d'ancrage.
    /// </summary>
    public sealed class WristTawafHud : MonoBehaviour
    {
        [SerializeField] private Text counterText;
        [SerializeField] private HajjTawafDemo tawafDemo;
        [SerializeField] private HajarAlAswadTrigger userLapTrigger;
        [SerializeField] private RitualWorkshopCoordinator workshopCoordinator;
        [SerializeField] private HajjPostTawafRitualCoordinator postTawafCoordinator;

        private void Awake()
        {
            if (tawafDemo == null)
            {
                tawafDemo = FindAnyObjectByType<HajjTawafDemo>();
            }

            if (userLapTrigger == null)
            {
                userLapTrigger = FindAnyObjectByType<HajarAlAswadTrigger>();
            }

            if (workshopCoordinator == null)
            {
                workshopCoordinator = FindAnyObjectByType<RitualWorkshopCoordinator>();
            }

            if (postTawafCoordinator == null)
            {
                postTawafCoordinator = FindAnyObjectByType<HajjPostTawafRitualCoordinator>();
            }
        }

        private void OnEnable()
        {
            if (tawafDemo != null)
            {
                tawafDemo.LapChanged += OnLapChanged;
            }

            if (userLapTrigger != null)
            {
                userLapTrigger.LapCompleted += OnUserLapCompleted;
            }

            if (workshopCoordinator != null)
            {
                workshopCoordinator.ProgressChanged += OnWorkshopProgressChanged;
            }

            if (postTawafCoordinator != null)
            {
                postTawafCoordinator.StateChanged += RefreshText;
            }

            RefreshText();
        }

        private void OnDisable()
        {
            if (tawafDemo != null)
            {
                tawafDemo.LapChanged -= OnLapChanged;
            }

            if (userLapTrigger != null)
            {
                userLapTrigger.LapCompleted -= OnUserLapCompleted;
            }

            if (workshopCoordinator != null)
            {
                workshopCoordinator.ProgressChanged -= OnWorkshopProgressChanged;
            }

            if (postTawafCoordinator != null)
            {
                postTawafCoordinator.StateChanged -= RefreshText;
            }
        }

        public void Configure(Text text)
        {
            counterText = text;
            RefreshText();
        }

        private void OnLapChanged(int completed, int total) => RefreshText();
        private void OnUserLapCompleted(int laps) => RefreshText();
        private void OnWorkshopProgressChanged(int completed, int total) => RefreshText();

        private void RefreshText()
        {
            if (counterText == null)
            {
                return;
            }

            int userLaps = userLapTrigger != null ? userLapTrigger.CompletedLaps : 0;
            int totalLaps = tawafDemo != null ? tawafDemo.TotalLaps : 1;
            int crowdLaps = tawafDemo != null ? tawafDemo.CompletedLaps : 0;
            string workshop = workshopCoordinator != null
                ? $"\nRepères : {workshopCoordinator.CompletedCount}/{workshopCoordinator.TotalCount}"
                : string.Empty;
            string postTawaf = string.Empty;
            if (postTawafCoordinator != null && postTawafCoordinator.IsPostTawafUnlocked)
            {
                string wd = postTawafCoordinator.IsWuduCompleted ? "OK" : "...";
                string pr = postTawafCoordinator.IsPrayerCompleted ? "OK" : "...";
                postTawaf = $"\nWudu : {wd} | 2 Raka'at : {pr}";
            }

            counterText.text = $"Tawaf : {userLaps}/{totalLaps} (Foule {crowdLaps}/{totalLaps}){workshop}{postTawaf}";
        }
    }
}
