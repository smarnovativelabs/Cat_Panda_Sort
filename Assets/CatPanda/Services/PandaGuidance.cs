using UnityEngine;
using UnityEngine.UI;

namespace CatPanda
{
    public sealed partial class PandaServices
    {
        const string LessonKey="CatPanda.TutorialStep", DoneKey="CatPanda.TutorialViewed";
        const float ToolReadingTime=2.5f;
        // Keep the persisted lesson numbers stable across upgrades.
        static readonly Lesson[] lessonOrder={Lesson.Move,Lesson.Look,Lesson.Pick,Lesson.Place,Lesson.Search,Lesson.Magnet,Lesson.Ride,Lesson.Capacity};
        static readonly string[] lessonText={
            "Move with the joystick.",
            "Swipe right side to look.",
            "Tap PICK to grab this item.",
            "Tap PLACE. The first item on a rack decides what that rack holds.",
            "SEARCH finds matches. Empty hands? Aim at a stocked rack.",
            "MAGNET collects matching items. Hands full? Place or drop an item.",
            "Run to rack takes you to the right shelf. Pay {0} cash on arrival.",
            "Use + beside Collected Items to add carry slots."
        };
        bool tutorialPending,TutorialActive;
        Lesson lesson;
        RectTransform lessonPanel,connectionPanel;
        Text lessonLabel,stepLabel,connectionLabel;
        bool wasReady,wasSeeking;
        RectTransform lessonNext;
        Text tapHint;
        float readingTime;
        static string LessonCopy(string key)=>TranslateText(key,PandaFloor.RackRidePrice.ToString());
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
            int saved=replay?0:Mathf.Clamp(PlayerPrefs.GetInt(LessonKey),0,(int)Lesson.Ride);
            // Older saves showed Ride between picking the first toy and placing it.
            if(saved==(int)Lesson.Ride && Player.Stock.PlacedCount==0)saved=(int)Lesson.Place;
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
            lesson=next;gestureTotal=readingTime=0;
            lessonNext=null;tapHint=null;
            Player.Train(next);
            previousPosition=Player.transform.position;previousYaw=Player.transform.eulerAngles.y;
            PlayerPrefs.SetInt(LessonKey,(int)next);PlayerPrefs.Save();
            var data=GameplayData();data.tutorialStep=next.ToString().ToLowerInvariant();
            TrackGameplay("tutorial_step",data);
            RemoveWidget(ref lessonPanel);
            EnsureOverlay();
            CreateSpotlight();
            bool tools=next>=Lesson.Search;
            var panel=Box("Guided tutorial",safe,0,0,0,0,Color.white);
            PandaSkin.Decorate(panel,"Panel");panel.raycastTarget=false;
            // Keep the sight line, right-side swipe and route marker unobstructed.
            lessonPanel=tools
                ? PandaPlayerHud.Dock(panel.rectTransform,.5f,.5f,0,0,480,212)
                : PandaPlayerHud.Dock(panel.rectTransform,1,1,-225,-155,412,144);
            var banner=Icon("Step banner","Red",lessonPanel,.25f,.79f,.75f,1.12f);
            stepLabel=Label("Step",banner.transform,.09f,.12f,.91f,.88f,"",tools?27:21,Cream);
            stepLabel.alignByGeometry=true;PandaSkin.Outline(stepLabel);
            Icon("Tutorial cat","Mascot",lessonPanel,.70f,.25f,.95f,.79f);
            lessonLabel=Label("Guidance",lessonPanel,.065f,tools?.32f:.17f,.715f,.795f,"",tools?25:22,Ink);
            if(tools)
            {
                tapHint=Label("Tap hint",lessonPanel,.065f,.09f,.625f,.31f,Translate("Tap anywhere to continue"),18,new Color32(155,55,22,255));
                lessonNext=ButtonAt("Next",.635f,.065f,.945f,.32f,Translate("NEXT"),AdvanceTools,
                    parent:lessonPanel,face:"Green").transform.parent as RectTransform;
                tapHint.gameObject.SetActive(false);
                lessonNext.gameObject.SetActive(false);
            }
            else
            {
                var skip=ButtonAt("Tutorial action",.648f,-.095f,.951f,.265f,Translate("SKIP"),
                    ()=>EndTutorial(false),parent:lessonPanel,face:"Dark");
                var title=skip.GetComponentInChildren<Text>();
                title.rectTransform.anchorMax=new Vector2(.68f,.87f);title.alignByGeometry=true;
                Icon("Fast forward","Guide",skip.transform,.67f,.23f,.88f,.77f);
            }
            RefreshLessonText();
            lessonPanel.gameObject.SetActive(!menu && !Player.FinishingLessonPlacement);
            RefreshSpotlight(!menu && !choosingLanguage);
        }
        void RefreshLessonText()
        {
            int index=System.Array.IndexOf(lessonOrder,lesson);
            string key=lessonText[index];
            wasReady=Player.LessonReady;
            wasSeeking=Player.CanSeek;
            if(lesson==Lesson.Place && !wasReady)key=wasSeeking?"Walk to the marked rack":"MATCHING RACK";
            if(lesson==Lesson.Pick && !wasReady)key="Looking at a nearby item...";
            stepLabel.text=Translate("STEP")+" "+(index+1)+" / "+lessonText.Length;
            lessonLabel.text=LessonCopy(key);
        }
        void AdvanceTools()
        {
            if(!TutorialActive||menu||choosingLanguage||lesson<Lesson.Search||Player.FinishingLessonPlacement||
                readingTime<ToolReadingTime)return;
            int next=System.Array.IndexOf(lessonOrder,lesson)+1;
            if(next==lessonOrder.Length)EndTutorial(true);
            else EnterLesson(lessonOrder[next]);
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
                bool showLesson=visible && !Player.FinishingLessonPlacement;
                if(showLesson && (wasReady!=Player.LessonReady || wasSeeking!=Player.CanSeek))RefreshLessonText();
                if(lessonPanel.gameObject.activeSelf!=showLesson)
                {
                    lessonPanel.gameObject.SetActive(showLesson);
                    previousPosition=Player.transform.position;previousYaw=Player.transform.eulerAngles.y;
                    if(showLesson)RefreshLessonText();
                }
                if(showLesson && lessonNext && readingTime<ToolReadingTime)
                {
                    readingTime+=Time.unscaledDeltaTime;
                    if(readingTime>=ToolReadingTime)
                    {
                        lessonNext.gameObject.SetActive(true);
                        tapHint.gameObject.SetActive(true);
                    }
                }
                RefreshSpotlight(visible);
                if(visible && (lesson==Lesson.Move||lesson==Lesson.Look))
                {
                    var current=Player.transform.position;float yaw=Player.transform.eulerAngles.y;
                    gestureTotal+=lesson==Lesson.Move?Vector3.ProjectOnPlane(current-previousPosition,Vector3.up).magnitude:
                        Mathf.Abs(Mathf.DeltaAngle(previousYaw,yaw));
                    previousPosition=current;previousYaw=yaw;
                    if(gestureTotal>=(lesson==Lesson.Move?1.5f:45f))EnterLesson(lesson==Lesson.Move?Lesson.Look:Lesson.Pick);
                }
            }
            bool showConnection=visible && !TutorialActive && internet.ConnectionProblem;
            if(showConnection && !connectionPanel)
            {
                EnsureOverlay();
                connectionPanel=PandaPlayerHud.Dock(Box("Connection notice",safe,0,0,0,0,Color.white).rectTransform,0,0,208,240,376,96);
                var background=connectionPanel.GetComponent<Image>();PandaSkin.Decorate(background,"Dark");background.raycastTarget=false;
                connectionLabel=Label("Connection state",connectionPanel,.075f,.16f,.587f,.84f,"",19,Cream);
                var retry=ButtonAt("Retry connection",.618f,.20f,.927f,.80f,Translate("Retry"),internet.CheckNow,parent:connectionPanel,face:"Gold");
                retry.GetComponentInChildren<Text>().resizeTextMaxSize=22;
                PandaSkin.Pop(connectionPanel);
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
