using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CatPanda
{
    public sealed partial class PandaServices
    {
        public bool ConnectionBlocked => !internet || !internet.isActiveAndEnabled ||
            !internet.IsReady || internet.Status!=ConnectivityStatus.Online;

        RectTransform connectionGate;
        Text connectionTitle,connectionMessage,connectionHint;
        float firstCheckStarted,retryUntil;
        bool wasChecking,wasInGame;

        void UpdateConnection()
        {
            if(!ConnectionBlocked)
            {
                if(!connectionGate)return;
                RemoveWidget(ref connectionGate);
                if(Player)Player.SetMenu(menu || choosingLanguage);
                Track("internet_restored");
                retryUntil=0;
                return;
            }

            bool inGame=Initialized;
            bool checking=Time.realtimeSinceStartup<retryUntil || !internet || !internet.IsReady ||
                (internet.Status!=ConnectivityStatus.Offline && !internet.ConnectionProblem);
            // Let a fast first probe finish behind the opening. Activation is locked immediately.
            if(!inGame && checking && !connectionGate && Time.realtimeSinceStartup-firstCheckStarted<.65f)return;
            if(!connectionGate)
            {
                if(Player)Player.SetMenu(true);
                UpdateCountdown(0);
                ShowConnectionGate();
                Track("internet_gate_shown",inGame?"game":"startup");
            }
            else if(wasChecking==checking && wasInGame==inGame)return;
            wasChecking=checking;wasInGame=inGame;
            connectionTitle.text=Translate(inGame?"NO CONNECTION":"INTERNET REQUIRED");
            connectionMessage.text=Translate(checking?"Checking internet connection...":"Internet is required to play.");
            connectionHint.text=Translate(checking?"Please wait or tap RETRY.":inGame?
                "Your progress is saved. Reconnect to continue.":"Reconnect, then tap RETRY.");
        }

        void ShowConnectionGate()
        {
            if(!EventSystem.current && !FindFirstObjectByType<EventSystem>())
                new GameObject("Sorting UI Input",typeof(EventSystem),typeof(StandaloneInputModule)).transform.SetParent(transform,false);
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
            EnsureOverlay();
            // A separate sorting layer keeps any active menu and in-flight purchase intact.
            connectionGate=Rect("Internet gate",overlay.transform,0,0,1,1);
            var canvas=connectionGate.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting=true;canvas.sortingOrder=900;
            connectionGate.gameObject.AddComponent<GraphicRaycaster>();
            var group=connectionGate.gameObject.AddComponent<CanvasGroup>();
            Box("Block input",connectionGate,0,0,1,1,new Color32(31,15,14,192));
            var bounds=Rect("Safe area",connectionGate,0,0,1,1);
            bounds.anchorMin=safe.anchorMin;bounds.anchorMax=safe.anchorMax;
            var panel=PandaPlayerHud.Dock(Icon("Connection panel","Panel",bounds,0,0,1,1).rectTransform,.5f,.5f,0,0,650,330);
            var banner=Icon("Title banner","Red",panel,.135f,.721f,.865f,.938f);
            connectionTitle=Label("Title",banner.transform,.08f,.13f,.92f,.87f,"",33,Cream);
            PandaSkin.Outline(connectionTitle);
            connectionMessage=Label("Connection state",panel,.06f,.51f,.94f,.69f,"",30,Ink);
            connectionHint=Label("Reconnect hint",panel,.075f,.347f,.925f,.516f,"",23,Ink);
            var retry=ButtonAt("Retry connection",.29f,.096f,.71f,.303f,Translate("RETRY"),RetryConnection,parent:panel,face:"Gold");
            Icon("Refresh","Retry",retry.transform,.094f,.213f,.237f,.787f);
            var text=retry.transform.Find("Label").GetComponent<RectTransform>();
            text.anchorMin=new Vector2(.244f,.13f);text.anchorMax=new Vector2(.756f,.87f);
            PandaSkin.Open(panel,group);
        }

        void RetryConnection()
        {
            if(!internet || Time.realtimeSinceStartup<retryUntil)return;
            retryUntil=Time.realtimeSinceStartup+2f;
            Track("internet_retry");
            internet.CheckNow();
        }
    }
}
