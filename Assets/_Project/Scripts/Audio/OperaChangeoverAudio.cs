using System.Collections;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Audio
{
    // The stage can return to either destination on a new GO, undo, or restored checkpoint.
    public sealed class OperaChangeoverAudio : MonoBehaviour
    {
        const string PaintedDoor = "Socket_STAGE_Paint";
        RoomGraphManager graph;
        CueSystem desk;
        Transform lever;
        AudioSource street;
        float streetGain;
        Coroutine mechanism;

        void Start()
        {
            graph = GetComponent<RoomGraphManager>();
            desk = CueSystem.Find();
            lever = FindAnyObjectByType<CueGo>().transform;
            street = NightStreet(transform, graph.FrameOf(PaintedDoor).Center, 14f);
            desk.Went += OnGo;
        }

        void OnGo(CueResolution cue)
        {
            SoundPlayer.PlayAt(SoundId.MonumentLatch, lever.position, .82f, .88f);
            if (mechanism != null) StopCoroutine(mechanism);
            mechanism = StartCoroutine(SceneryPass());
        }

        IEnumerator SceneryPass()
        {
            yield return new WaitForSeconds(.32f);
            SoundPlayer.PlayAt(SoundId.MonumentCreak, graph.FrameOf(PaintedDoor).Center, .81f, .80f);
            mechanism = null;
        }

        void Update()
        {
            if (!street) return;
            bool open = graph.Graph.PartnerOf(PaintedDoor) == "Socket_STREET_S"
                && graph.IsTraversable(PaintedDoor) && !desk.Busy;
            var room = graph.PlayerRoom;
            bool audible = open && room != null && (room.RoomId == "Room_STAGE"
                || room.RoomId == "Room_WINGR" || room.RoomId == "Room_STREET");
            streetGain = Mathf.MoveTowards(streetGain, audible ? .86f : 0f, Time.deltaTime * 1.2f);
            street.volume = streetGain * AudioBus.Effective(AudioBusId.Ambient);
            if (streetGain > 0f && !street.isPlaying) PlayStreet(street);
            if (streetGain == 0f && street.isPlaying) street.Stop();
        }

        void OnDestroy()
        {
            if (desk) desk.Went -= OnGo;
        }

        // Only called immediately before the single-scene load from the painted door.
        // Keep the mixer voice alive through the blackout. Return it to the next scene
        // even if that scene is not the street, so nothing can outlive the visit.
        internal void CarryStreetLoop()
        {
            if (!street || !street.isPlaying) return;
            var loop = street;
            street = null;
            loop.transform.SetParent(null, true);
            DontDestroyOnLoad(loop.gameObject);
            SceneManager.sceneLoaded += Adopt;
            void Adopt(Scene scene, LoadSceneMode mode)
            {
                if (mode != LoadSceneMode.Single) return;
                SceneManager.sceneLoaded -= Adopt;
                if (!loop) return;
                SceneManager.MoveGameObjectToScene(loop.gameObject, scene);
                var arrival = scene.name == OperaSanctuaryProgress.Street
                    ? FindAnyObjectByType<Playtests.ParadoxStreetArrival>() : null;
                if (arrival) arrival.ReceiveCart(loop);
                else Destroy(loop.gameObject);
            }
        }

        internal static void PlayStreet(AudioSource source)
        {
            source.timeSamples = (int)((AudioSettings.dspTime * source.clip.frequency) % source.clip.samples);
            source.Play();
        }

        internal static AudioSource NightStreet(Transform owner, Vector3 position, float distance) =>
            Emitter(owner, "Street cart", Resources.Load<AudioClip>("C7_NightStreet"), position, distance);

        internal static AudioSource Emitter(Transform owner, string name, AudioClip clip, Vector3 position, float distance)
        {
            var point = new GameObject(name);
            point.transform.SetParent(owner, false);
            point.transform.position = position;
            var source = point.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.loop = true;
            source.volume = 0f;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2.2f;
            source.maxDistance = distance;
            source.dopplerLevel = 0f;
            return source;
        }
    }
}
