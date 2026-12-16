using System;
using UnityEngine;

namespace Xarc.InsightView
{
    /// <summary>
    /// Plays per-part <see cref="AudioClip"/> narration or falls back to runtime TTS / UI subtitle narration
    /// when a user grabs a 3D part or taps an entry in the interactive BOM drawer.
    /// </summary>
    public class SOPAudioFeedbackController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ExplodedObjectController controller;
        [SerializeField] private MonoBehaviour interactionEventsBehaviour;
        [SerializeField] private AudioSource audioSource;

        [Header("Settings")]
        [SerializeField] private bool enableAudioFeedback = true;
        [SerializeField] private bool allowTtsFallback = true;

        private IPartInteractionEvents interactionEvents;
        private Transform lastNarratedPart;
        private float lastNarrationTime = -10f;
        private const float DebounceSeconds = 0.25f;

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject androidTts;
        private bool ttsInitialized;
        private bool ttsInitializing;
        private string pendingUtterance;

        private class TtsInitListener : AndroidJavaProxy
        {
            private readonly Action<int> initCallback;
            public TtsInitListener(Action<int> callback) : base("android.speech.tts.TextToSpeech$OnInitListener")
            {
                initCallback = callback;
            }

            public void onInit(int status) => initCallback?.Invoke(status);
        }
#endif

        public bool EnableAudioFeedback
        {
            get => enableAudioFeedback;
            set
            {
                enableAudioFeedback = value;
                if (!enableAudioFeedback) StopAllFeedback();
            }
        }

        public string LastSpokenText { get; private set; }
        public event Action<Transform, string> OnNarrationTriggered;

        public void Configure(
            ExplodedObjectController targetController,
            MonoBehaviour eventsBehaviour,
            bool enabledFlag,
            bool ttsFallbackFlag)
        {
            controller = targetController;
            interactionEventsBehaviour = eventsBehaviour;
            enableAudioFeedback = enabledFlag;
            allowTtsFallback = ttsFallbackFlag;
        }

        private void Awake()
        {
            if (controller == null)
                controller = GetComponent<ExplodedObjectController>();

            interactionEvents = (interactionEventsBehaviour as IPartInteractionEvents)
                                ?? GetComponent<IPartInteractionEvents>();

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    audioSource.playOnAwake = false;
                    audioSource.spatialBlend = 0f;
                }
            }
        }

        private void OnEnable()
        {
            if (interactionEvents != null)
                interactionEvents.OnPartInteraction += HandlePartInteraction;
        }

        private void OnDisable()
        {
            if (interactionEvents != null)
                interactionEvents.OnPartInteraction -= HandlePartInteraction;

            StopAllFeedback();
        }

        private void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (androidTts != null)
            {
                try
                {
                    androidTts.Call<int>("stop");
                    androidTts.Call("shutdown");
                    androidTts.Dispose();
                }
                catch (Exception)
                {
                    // Ignore Android Java teardown errors on exit.
                }
                androidTts = null;
                ttsInitialized = false;
            }
#endif
        }

        private void HandlePartInteraction(GameObject target, PartInteractionEventType eventType)
        {
            if (!enableAudioFeedback || target == null) return;
            if (eventType != PartInteractionEventType.GrabStart) return;
            PlayPartFeedback(target.transform);
        }

        /// <summary>
        /// Triggers SOP audio clip or TTS narration for the specified part.
        /// Safely debounces duplicate consecutive triggers and flushes prior utterances.
        /// </summary>
        public void PlayPartFeedback(Transform part)
        {
            if (!enableAudioFeedback || part == null || controller == null)
                return;

            if (lastNarratedPart == part && Time.unscaledTime - lastNarrationTime < DebounceSeconds)
                return;

            if (!controller.TryGetPartConfig(part, out var cfg) || cfg == null)
                return;

            lastNarratedPart = part;
            lastNarrationTime = Time.unscaledTime;

            var spokenText = BuildNarrationText(cfg, part.name);

            if (cfg.audioClip != null && audioSource != null)
            {
                StopTts();
                audioSource.Stop();
                audioSource.PlayOneShot(cfg.audioClip);
                LastSpokenText = spokenText;
                OnNarrationTriggered?.Invoke(part, spokenText);
                return;
            }

            if (allowTtsFallback && cfg.useTtsFallback && !string.IsNullOrWhiteSpace(spokenText))
            {
                if (audioSource != null) audioSource.Stop();
                SpeakTts(spokenText);
                LastSpokenText = spokenText;
                OnNarrationTriggered?.Invoke(part, spokenText);
            }
        }

        public void StopAllFeedback()
        {
            if (audioSource != null && audioSource.isPlaying)
                audioSource.Stop();
            StopTts();
        }

        public static string BuildNarrationText(ExplodedPartConfig cfg, string fallbackName)
        {
            var title = !string.IsNullOrWhiteSpace(cfg.displayName) ? cfg.displayName.Trim() : fallbackName;
            var caution = !string.IsNullOrWhiteSpace(cfg.cautionText) ? cfg.cautionText.Trim() : string.Empty;
            var desc = !string.IsNullOrWhiteSpace(cfg.description) ? cfg.description.Trim() : string.Empty;

            if (!string.IsNullOrEmpty(caution) && !string.IsNullOrEmpty(desc))
                return $"{title}. {caution}. {desc}";
            if (!string.IsNullOrEmpty(caution))
                return $"{title}. {caution}";
            if (!string.IsNullOrEmpty(desc))
                return $"{title}. {desc}";
            return title;
        }

        private void SpeakTts(string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (androidTts == null && !ttsInitializing)
            {
                ttsInitializing = true;
                pendingUtterance = text;
                try
                {
                    using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    var listener = new TtsInitListener(status =>
                    {
                        ttsInitializing = false;
                        ttsInitialized = status == 0;
                        if (ttsInitialized && !string.IsNullOrEmpty(pendingUtterance))
                        {
                            var queued = pendingUtterance;
                            pendingUtterance = null;
                            DispatchAndroidSpeak(queued);
                        }
                    });
                    androidTts = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, listener);
                }
                catch (Exception)
                {
                    ttsInitializing = false;
                }
                return;
            }

            if (ttsInitializing)
            {
                pendingUtterance = text;
                return;
            }

            if (ttsInitialized)
                DispatchAndroidSpeak(text);
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void DispatchAndroidSpeak(string text)
        {
            if (androidTts == null || string.IsNullOrEmpty(text)) return;
            try
            {
                // QUEUE_FLUSH = 0
                using var paramsBundle = new AndroidJavaObject("android.os.Bundle");
                androidTts.Call<int>("speak", text, 0, paramsBundle, "InsightViewSOP");
            }
            catch (Exception)
            {
                // Ignore TTS bridge failure on unsupported OS builds.
            }
        }
#endif

        private void StopTts()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            pendingUtterance = null;
            if (androidTts != null && ttsInitialized)
            {
                try { androidTts.Call<int>("stop"); } catch (Exception) { }
            }
#endif
        }
    }
}
