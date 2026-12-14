using UnityEngine;

public sealed class WalkerShowcase : MonoBehaviour
{
    public GameObject[] walkers;
    public AnimationClip[] walks;
    public Vector3[] starts, ends;
    public float[] heights;
    public Camera lens;
    float elapsed;
    int shown = -1;
    readonly string[] labels = { "Coal   /   Happy Bounce", "Candle   /   Tiptoe Flicker", "Ghost   /   Shy Tiptoe", "Giant   /   Toddler Wobble", "Circus Giraffe   /   Elegant Stroll", "Royal Giraffe   /   Elegant Stroll" };
    void LateUpdate()
    {
        int index = (int)(elapsed / 6f) % walkers.Length;
        float local = elapsed % 6f;
        if (shown != index) {
            for(int j=0;j<walkers.Length;j++) walkers[j].SetActive(j==index);
            shown=index;
        }
        walks[index].SampleAnimation(walkers[index], Mathf.Min(local,walks[index].length));
        Vector3 forward = Vector3.ProjectOnPlane(ends[index]-starts[index],Vector3.up).normalized;
        if(forward.sqrMagnitude<.5f)forward=Vector3.back;
        float h=heights[index];
        Vector3 aim=Vector3.Lerp(starts[index],ends[index],Mathf.Clamp01((local-.5f)/4.4f));
        aim.y=starts[index].y;
        lens.orthographicSize=h*.74f;
        lens.transform.position=aim+h*(forward*2.4f+Vector3.Cross(Vector3.up,forward)*2.6f+Vector3.up*.8f);
        lens.transform.LookAt(aim);
        elapsed+=Time.deltaTime;
    }
    void OnGUI() {
        if(shown<0)return;
        var style=new GUIStyle(GUI.skin.label){fontSize=Mathf.RoundToInt(Screen.height*.035f),fontStyle=FontStyle.Bold};
        GUI.Label(new Rect(24,14,Screen.width-48,55), labels[shown],style);
    }
}
