using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Playtests
{
    [Serializable] public sealed class ParadoxWalkRoute
    {
        public string[] names;
        public Vector3[] main;
        public Vector3[] inspection;
        public Vector3[] overlook;

        public IEnumerable<(string name, Vector3 point)> Points(bool detours)
        {
            for (int i = 0; i < main.Length; ++i)
            {
                var name = names[i];
                if (detours && name == "Lower gallery")
                {
                    for (int j = 0; j < inspection.Length; ++j)
                        yield return ($"Inspection {j + 1}", inspection[j]);
                    yield return ("Cistern entrance from inspection", main[7]);
                    ++i;
                    continue;
                }
                if (detours && name == "Aqueduct turn")
                {
                    for (int j = 0; j < overlook.Length; ++j)
                        yield return ($"Overlook {j + 1}", overlook[j]);
                    yield return ("Overlook return west", overlook[1]);
                    yield return ("Overlook return to gallery", overlook[0]);
                }
                yield return (name, main[i]);
            }
        }
    }
}
