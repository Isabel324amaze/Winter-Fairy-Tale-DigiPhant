using System;
using UnityEngine;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    const float CueLead = 1.65f, TeamLead = 2f, CueFade = .16f;
    // Four beats at about 160 BPM, allowing for a slightly early drum attack.
    const float MinimumWaveGap = 1.45f;
    const float ScoreVolume = .38f;
    const string ScoreResource = "BossBattle/Guobao Tegong 2 Theme";

    [Serializable]
    sealed class ScoreChart
    {
        public ScoreWave[] waves;
        public ScoreWave[] coalWaves;
        public float loopFirstDrop;
    }

    [Serializable]
    struct ScoreWave
    {
        public float drop;
        public float time;
        public int count;
    }

    ScoreChart score;
    AudioSource scoreAudio, scoreRepeatAudio;
    double scoreDspStart;
    float scoreGameStart, scoreLength, scoreRepeatLength, scorePickup;
    int scoreIndex, scoreLoop;
    bool scoreStarted;

    internal bool OwnsMusic => scoreStarted && scoreAudio && (challenge != null ? !challenge.ScoreEnding : impacts < goal);

    // PlayScheduled and the cue clock share the same DSP timeline. The batch
    // clock runs the same chart in editor tests without needing an audio device.
    float CueClock => !scoreStarted ? clock :
        scoreAudio ? (float)(AudioSettings.dspTime - scoreDspStart) : clock - scoreGameStart;

    string ShowcaseMusic => enemy.order switch
    {
        2 => "BossBattle/Mistwood Nocturne",
        3 => "BossBattle/Lanterns Below",
        4 => "BossBattle/Birthday Procession",
        _ => null
    };

    void LoadScore()
    {
        if (ShowcaseMusic != null)
        {
            var ambience = Resources.Load<AudioClip>(ShowcaseMusic);
            if (ambience)
            {
                scoreAudio = AddScoreAudio(ambience, true);
                scoreAudio.volume = 0f;
                scoreAudio.Play();
                scoreStarted = true;
            }
            return;
        }
        nextWave = introEnd;
        var asset = Resources.Load<TextAsset>(ScoreResource + " Cues");
        var clip = Resources.Load<AudioClip>(ScoreResource);
        if (!asset || !clip) return;
        var chart = JsonUtility.FromJson<ScoreChart>(asset.text);
        scoreLength = (float)clip.samples / clip.frequency;
        var notes = enemy.bossId == "coal" ? chart?.coalWaves ?? chart?.waves : chart?.waves;
        if (notes == null || notes.Length == 0) return;
        var repeat = Resources.Load<AudioClip>(ScoreResource + " Loop");
        scoreRepeatLength = repeat ? (float)repeat.samples / repeat.frequency : scoreLength;
        scorePickup = scoreLength - scoreRepeatLength;
        if (repeat && (!(scorePickup > 0) || !(chart.loopFirstDrop >= scorePickup) ||
            !(notes[0].time - chart.loopFirstDrop >= Window)))
            return;
        if (scoreRepeatLength - notes[notes.Length - 1].time + notes[0].time < MinimumWaveGap) return;
        for (int i = 0; i < notes.Length; i++)
        {
            var wave = notes[i];
            if (wave.count < 1 || wave.count > 3 || !(wave.drop >= 0) ||
                !(wave.time - wave.drop >= Window) || !(wave.time < scoreLength) ||
                (i > 0 && (wave.drop <= notes[i - 1].drop || wave.time - notes[i - 1].time < MinimumWaveGap)))
                return;
        }
        chart.waves = notes;
        score = chart;
        if (Application.isBatchMode) return;
        scoreAudio = AddScoreAudio(clip, !repeat);
        if (repeat) scoreRepeatAudio = AddScoreAudio(repeat, true);
    }

    AudioSource AddScoreAudio(AudioClip clip, bool loop)
    {
        var audio = gameObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.loop = loop;
        audio.spatialBlend = 0f;
        audio.volume = ScoreVolume;
        audio.clip = clip;
        return audio;
    }

    void UpdateScore()
    {
        if (ShowcaseMusic != null)
        {
            if (scoreAudio)
            {
                bool leaving = challenge != null && challenge.ScoreEnding;
                scoreAudio.volume = Mathf.MoveTowards(scoreAudio.volume, leaving ? 0f : .65f,
                    Time.unscaledDeltaTime * (leaving ? .46f : .40f));
            }
            return;
        }
        if (clock < introEnd) return;
        if (score == null)
        {
            if (challenge == null && clock >= nextWave && hits < goal) Wave();
            return;
        }

        if (!scoreStarted)
        {
            scoreStarted = true;
            scoreGameStart = clock;
            if (scoreAudio)
            {
                scoreDspStart = AudioSettings.dspTime + RideWaitingMusic.FadeSeconds;
                scoreAudio.PlayScheduled(scoreDspStart);
                if (scoreRepeatAudio)
                    scoreRepeatAudio.PlayScheduled(scoreDspStart + scoreLength);
            }
        }

        if (scoreAudio)
        {
            bool defeated = challenge != null ? challenge.Completed : impacts >= goal;
            scoreAudio.volume = Mathf.MoveTowards(scoreAudio.volume, defeated ? 0f : ScoreVolume,
                ScoreVolume * Time.unscaledDeltaTime / (defeated ? .75f : .40f));
            if (scoreRepeatAudio) scoreRepeatAudio.volume = scoreAudio.volume;
        }
        if (challenge != null || hits >= goal) return;

        float now = CueClock;
        cues.RemoveAll(c => now > c.due + Window + CueFade &&
            (!c.hit || clock > c.hitAt + .55f));
        while (true)
        {
            var wave = score.waves[scoreIndex];
            // The repeat clip starts at the pickup, so it has a shorter period than the first play.
            float cycle = scoreLoop * scoreRepeatLength;
            float drop = (scoreLoop > 0 && scoreIndex == 0 && scorePickup > 0 ? score.loopFirstDrop : wave.drop) + cycle;
            if (now < drop) return;
            float due = wave.time + cycle;
            // On a delayed frame ignore prompts whose hit window has already passed.
            if (now <= due + Window) Wave(drop, due, wave.count);
            AdvanceScore();
        }
    }

    void AdvanceScore()
    {
        if (++scoreIndex < score.waves.Length) return;
        scoreIndex = 0;
        scoreLoop++;
    }
}
}
