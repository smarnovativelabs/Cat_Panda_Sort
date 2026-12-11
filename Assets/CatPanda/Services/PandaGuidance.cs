using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    public sealed partial class PandaServices
    {
        const string LessonKey="CatPanda.TutorialStep", DoneKey="CatPanda.TutorialViewed";
        static readonly string[] lessonText={
            "Move with the joystick.",
            "Swipe right side to look.",
            "Tap PICK to grab the item you are aiming at.",
            "Tap PLACE. The first item on a rack decides what that rack holds.",
            "SEARCH finds matches. Empty hands? Aim at a stocked rack.",
            "MAGNET collects matching items. Hands full? Place or drop an item.",
            "Increase your permanent carry capacity."
        };
        bool tutorialPending,TutorialActive;
        Lesson lesson;
        RectTransform lessonPanel,connectionPanel;
        Text lessonLabel,connectionLabel;
        Vector3 previousPosition;
        float previousYaw,gestureTotal,nextReviewCheck;

        void ScheduleTutorial()
        {
            tutorialPending=PlayerPrefs.HasKey(LessonKey) ||
                (!PlayerPrefs.HasKey(DoneKey) && !Player.Stock.Restored);
        }
        void BeginTutorial(bool replay)
        {
            tutorialPending=false;TutorialActive=true;
            int saved=replay?0:Mathf.Clamp(PlayerPrefs.GetInt(LessonKey),0,(int)Lesson.Capacity);
            if(saved==(int)Lesson.Place && Player.Stock.InventoryCount==0)saved=(int)Lesson.Pick;
            var data=GameplayData();data.tutorialStep=((Lesson)saved).ToString().ToLowerInvariant();
            TrackGameplay(replay?"tutorial_replay":PlayerPrefs.HasKey(LessonKey)?"tutorial_resume":"tutorial_begin",data);
            EnterLesson((Lesson)saved);
        }
        void EnterLesson(Lesson next)
        {
            if(next==Lesson.Pick && Player.Stock.InventoryCount>=Player.Stock.InventoryCapacity)next=Lesson.Place;
            if(next==Lesson.Pick && Player.Stock.PlacedCount+Player.Stock.InventoryCount>=Player.Stock.ToyCount)
                next=Player.Stock.InventoryCount>0?Lesson.Place:Lesson.Search;
            lesson=next;gestureTotal=0;
            Player.Train(next);
            previousPosition=Player.transform.position;previousYaw=Player.transform.eulerAngles.y;
            PlayerPrefs.SetInt(LessonKey,(int)next);PlayerPrefs.Save();
            var data=GameplayData();data.tutorialStep=next.ToString().ToLowerInvariant();
            TrackGameplay("tutorial_step",data);
            RemoveWidget(ref lessonPanel);
            EnsureOverlay();
            CreateSpotlight();
            lessonPanel=PandaPlayerHud.Dock(Box("Guided tutorial",safe,0,0,0,0,Color.white).rectTransform,1,1,-199,-157,364,124);
            var background=lessonPanel.GetComponent<Image>();PandaSkin.Decorate(background,"Panel");background.raycastTarget=false;
            var cat=Box("Tutorial cat",lessonPanel,.70f,.40f,.91f,.90f,Color.white);
            PandaSkin.Decorate(cat,"Mascot");cat.raycastTarget=false;
            lessonLabel=Label("Guidance",lessonPanel,.08f,.16f,.68f,.86f,"",19,Ink);
            bool tools=next>=Lesson.Search;
            ButtonAt("Tutorial action",.68f,.075f,.955f,.42f,Translate(tools?(next==Lesson.Capacity?"DONE":"NEXT"):"SKIP"),
                ()=>{if(tools)AdvanceTools();else EndTutorial(false);},parent:lessonPanel);
            RefreshLessonText();
            lessonPanel.gameObject.SetActive(!menu);
            RefreshSpotlight(!menu && !choosingLanguage);
        }
        void RefreshLessonText()
        {
            string key=lessonText[(int)lesson];
            lessonLabel.text=((int)lesson+1)+" / "+lessonText.Length+"   "+Translate(key);
        }
        void AdvanceTools()
        {
            if(!TutorialActive||menu||lesson<Lesson.Search)return;
            if(lesson==Lesson.Capacity)EndTutorial(true);
            else EnterLesson((Lesson)((int)lesson+1));
        }
        void EndTutorial(bool completed)
        {
            if(!TutorialActive||menu)return;
            if(completed && !GrantSupply(SupplyKind.Cash,3,"floor1-guided-tutorial"))return;
            var data=GameplayData();data.tutorialStep=lesson.ToString().ToLowerInvariant();
            TrackGameplay(completed?"tutorial_complete":"tutorial_skip",data);
            PlayerPrefs.SetInt(DoneKey,1);PlayerPrefs.DeleteKey(LessonKey);PlayerPrefs.Save();
            TutorialActive=false;Player.Train(Lesson.None);CloseSpotlight();RemoveWidget(ref lessonPanel);
            if(completed)Player.Notify("Tutorial complete!");
        }
        void TutorialAction(string action)
        {
            if(!TutorialActive||menu)return;
            if(action=="pick" && lesson<Lesson.Place)EnterLesson(Lesson.Place);
            else if(action=="drop" && lesson==Lesson.Place && Player.Stock.InventoryCount==0)EnterLesson(Lesson.Pick);
            else if(action=="place" && lesson<=Lesson.Place)EnterLesson(Lesson.Search);
        }
        void UpdateGuidance()
        {
            bool visible=!menu&&!choosingLanguage;
            if(tutorialPending && visible)BeginTutorial(false);
            if(TutorialActive)
            {
                RefreshSpotlight(visible);
                bool showLesson=visible;
                if(lessonPanel.gameObject.activeSelf!=showLesson)
                {
                    lessonPanel.gameObject.SetActive(showLesson);
                    previousPosition=Player.transform.position;previousYaw=Player.transform.eulerAngles.y;
                    if(showLesson)RefreshLessonText();
                }
                if(visible && (lesson==Lesson.Move||lesson==Lesson.Look))
                {
                    var current=Player.transform.position;float yaw=Player.transform.eulerAngles.y;
                    gestureTotal+=lesson==Lesson.Move?Vector3.ProjectOnPlane(current-previousPosition,Vector3.up).magnitude:
                        Mathf.Abs(Mathf.DeltaAngle(previousYaw,yaw));
                    previousPosition=current;previousYaw=yaw;
                    if(gestureTotal>=(lesson==Lesson.Move?1.5f:45f))EnterLesson(lesson==Lesson.Move?Lesson.Look:Lesson.Pick);
                }
            }
            Player.ShowTask(!TutorialActive);
            bool showConnection=visible && !TutorialActive && internet.ConnectionProblem;
            if(showConnection && !connectionPanel)
            {
                EnsureOverlay();
                connectionPanel=PandaPlayerHud.Dock(Box("Connection notice",safe,0,0,0,0,Color.white).rectTransform,0,0,176,234,310,86);
                var background=connectionPanel.GetComponent<Image>();PandaSkin.Decorate(background,"Dark");background.raycastTarget=false;
                connectionLabel=Label("Connection state",connectionPanel,.075f,.12f,.62f,.88f,"",17,Cream);
                ButtonAt("Retry connection",.63f,.17f,.92f,.83f,Translate("Retry"),internet.CheckNow,parent:connectionPanel);
            }
            if(showConnection)
            {
                string key=internet.Status==ConnectivityStatus.Offline?"Offline — sorting is still available.":"Local network";
                if(lastConnectionKey!=key){lastConnectionKey=key;connectionLabel.text=Translate(key);}
            }
            else if(connectionPanel){RemoveWidget(ref connectionPanel);lastConnectionKey=null;}
        }
        string lastConnectionKey;
        void CheckReview()
        {
            if(Application.isEditor||!Application.isMobilePlatform||Time.unscaledTime<nextReviewCheck)return;
            nextReviewCheck=Time.unscaledTime+4;
            if(!CanInterruptGameplay||Player.Stock.PlacedCount<150||playedSeconds<300||Player.Stock.InventoryCount!=0||
                Time.unscaledTime-Player.LastControlTime<3 || !Application.isFocused || internet.ConnectionProblem)return;
#if CATPANDA_LIVE_SERVICES
            if(commerce && commerce.Busy)return;
#endif
            if(PlayerPrefs.HasKey("CatPanda.ReviewRequested"))return;
            reviewOnDismiss=true;ReviewAfterCompletion();
        }
        void ClearGuidance()
        {
            TutorialActive=tutorialPending=false;lastConnectionKey=null;
            CloseSpotlight();RemoveWidget(ref lessonPanel);RemoveWidget(ref connectionPanel);
        }
        void RemoveWidget(ref RectTransform widget)
        {
            if(widget){widget.gameObject.SetActive(false);Destroy(widget.gameObject);}
            widget=null;
        }
    }
}
