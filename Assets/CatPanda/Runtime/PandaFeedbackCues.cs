using System.Collections.Generic;
using MoreMountains.Feedbacks;
using UnityEngine;
using UnityEngine.Events;

namespace CatPanda
{
    // A small fixed bank shared by every toy and rack. Cues never mutate gameplay state.
    sealed class PandaFeedbackCues
    {
        sealed class SoundCue
        {
            public MMF_Player player;
            public MMF_Sound sound;
        }
        readonly Dictionary<AudioClip,SoundCue> clips=new Dictionary<AudioClip,SoundCue>();
        readonly MMF_Player haptic;
        public PandaFeedbackCues(Transform parent,params AudioClip[] sounds)
        {
            var bank=new GameObject("Action feedback").transform;bank.SetParent(parent,false);
            foreach(var clip in sounds)
            {
                if(!clip||clips.ContainsKey(clip))continue;
                var player=CreatePlayer(bank,clip.name);
                var sound=new MMF_Sound{Sfx=clip,PlayMethod=MMF_Sound.PlayMethods.Cached,SpatialBlend=0f,MinPitch=.99f,MaxPitch=1.01f,StopSoundOnFeedbackStop=true};
                player.AddFeedback(sound);player.Initialization();
                clips.Add(clip,new SoundCue{player=player,sound=sound});
            }
            haptic=CreatePlayer(bank,"Selection haptic");
            var ev=new MMF_Events{PlayEvents=new UnityEvent()};
            ev.PlayEvents.AddListener(TapDevice);
            haptic.AddFeedback(ev);haptic.Initialization();
        }
        static MMF_Player CreatePlayer(Transform parent,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            var player=go.AddComponent<MMF_Player>();
            player.InitializationMode=MMFeedbacks.InitializationModes.Script;
            player.CanPlayWhileAlreadyPlaying=true;
            return player;
        }
        public void Play(AudioClip clip,float volume)
        {
            if(!clip||!clips.TryGetValue(clip,out var cue))return;
            cue.sound.MinVolume=cue.sound.MaxVolume=volume;
            cue.player.PlayFeedbacks();
        }
        public void Tap()=>haptic.PlayFeedbacks();
        public void StopSounds()
        {
            foreach(var cue in clips.Values)cue.player.StopFeedbacks();
        }
        static void TapDevice()
        {
#if UNITY_ANDROID || UNITY_IOS
            if(Application.isMobilePlatform)Handheld.Vibrate();
#endif
        }
    }
}

