using UnityEngine;
using UnityEngine.SceneManagement;

namespace DigiPhant
{
    internal sealed class RideWaitingMusic : MonoBehaviour
    {
        const float ListeningVolume = .43f;
        internal const float FadeSeconds = .42f;
        AudioSource source;
        bool teamEntry;

        internal void SetTeamEntry(bool active) => teamEntry = active;
        float targetVolume = ListeningVolume;

        internal static RideWaitingMusic ForScene(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent<RideWaitingMusic>(out var existing)) return existing;
            var host = new GameObject("Carousel Waltz");
            SceneManager.MoveGameObjectToScene(host, scene);
            return host.AddComponent<RideWaitingMusic>();
        }

        void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.clip = Resources.Load<AudioClip>("DigiPhantRhythm/Carousel Waltz");
            if (source.clip) source.Play();
        }

        internal void SetRiding(bool riding) => targetVolume = riding ? 0f : ListeningVolume;

        void Update()
        {
            var battle = BossBattle.Active;
            float volume = battle && battle.OwnsMusic ? 0f : targetVolume;
            if (teamEntry) volume *= .32f;
            source.volume = Mathf.MoveTowards(source.volume, volume,
                ListeningVolume * Time.unscaledDeltaTime / FadeSeconds);
        }
    }
}
