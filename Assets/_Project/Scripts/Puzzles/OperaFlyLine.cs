using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    // Each line raises one half of the old cloth into the valance when its weight meets the brass mark.
    public sealed class OperaFlyLine : MonoBehaviour, IInteractable
    {
        const float StepHeight = 0.31f;
        [SerializeField] Transform weight;
        [SerializeField] Transform cloth;
        [SerializeField] int markedStop;
        [SerializeField] string lineId;
        Vector3 weightRest, clothRest;
        float position;
        int stop;

        public string Verb => UiText.Get("verb.flyLine");
        public bool CanInteract => stop < markedStop && Mathf.Approximately(position, stop);

        public void Configure(string id, int mark, Transform counterweight, Transform frontCloth)
        {
            lineId = id;
            markedStop = mark;
            weight = counterweight;
            cloth = frontCloth;
        }

        public static float MarkHeight(int mark) => 0.93f + StepHeight * mark;

        void Start()
        {
            weightRest = weight.localPosition;
            clothRest = cloth.localPosition;
            var progress = GameProgress.Current;
            while (stop < markedStop && progress.HasSeen(StopKey(stop + 1))) stop++;
            position = stop;
            Pose();
        }

        string StopKey(int index) => $"c7.opera.flyline.{lineId}.{index}";

        public void Interact()
        {
            if (!CanInteract) return;
            stop++;
            GameProgress.Current.MarkSeen(StopKey(stop));
        }

        void Update()
        {
            if (Mathf.Approximately(position, stop)) return;
            position = Mathf.MoveTowards(position, stop, 2.3f * Time.deltaTime);
            Pose();
        }

        void Pose()
        {
            weight.localPosition = weightRest + Vector3.up * (StepHeight * position);
            cloth.localPosition = clothRest + Vector3.up * (cloth.localScale.y * position / markedStop);
        }
    }
}
