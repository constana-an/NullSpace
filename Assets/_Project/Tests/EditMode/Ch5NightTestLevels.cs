using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>A small chapter 5 night level (Ch5_Night_Amendment §3) shared by the night P1 EditMode tests.</summary>
    internal static class Ch5NightTestLevels
    {
        /// <summary>Q6 moon (Ch5_Night_Amendment §0.5).</summary>
        public static readonly Vector3 Moon = new Vector3(-0.457f, -0.407f, 0.791f);

        /// <summary>
        /// <see cref="Ch5TestLevels.Base"/> plus a night: moon, time switch Room_H / H_1, a trigger star and a latching
        /// sensor star in Room_H, a night bridge F_2 that requires Star_T, a day-only SS_1 and a night-only SS_N, an
        /// occluding skylight in Room_S, a night goal and the NightFall hint.
        /// </summary>
        public const string Night = @"{
  ""levelId"": ""Ch5_N"",
  ""abilities"": { ""scale"": true },
  ""sun"": { ""night"": { ""direction"": { ""x"": -0.457, ""y"": -0.407, ""z"": 0.791 } } },
  ""timeSwitch"": { ""roomId"": ""Room_H"", ""nightDoors"": [""H_1""] },
  ""rooms"": [
    { ""roomId"": ""Room_S"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 8, ""y"": 4, ""z"": 8 }, ""ceiling"": true,
      ""scale"": { ""levels"": [""Half"", ""One"", ""Double""], ""initial"": ""One"" },
      ""apertures"": [ { ""id"": ""Sky_S"", ""wall"": ""Ceiling"", ""size"": 1.2, ""occlusion"": true } ],
      ""doors"": [ { ""socketId"": ""S_1"", ""wall"": ""North"", ""offset"": 0, ""kind"": ""Reconfigurable"" } ] },
    { ""roomId"": ""Room_H"", ""position"": { ""x"": 40, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 20, ""y"": 10, ""z"": 32 }, ""ceiling"": true,
      ""fixtures"": [ { ""id"": ""Sensor_H"", ""type"": ""Sensor"", ""face"": ""North"", ""center"": { ""x"": 0, ""y"": 2, ""z"": 16 }, ""latch"": true } ],
      ""doors"": [ { ""socketId"": ""H_1"", ""wall"": ""South"", ""offset"": 0, ""kind"": ""Reconfigurable"" },
                   { ""socketId"": ""H_2"", ""wall"": ""East"", ""offset"": 0, ""concealed"": true } ] }
  ],
  ""connections"": [ { ""a"": ""S_1"", ""b"": ""H_1"" } ],
  ""figures"": [
    { ""id"": ""F_1"", ""shape"": ""Door"", ""socket"": ""H_2"",
      ""eye"": { ""x"": 40, ""y"": 1.65, ""z"": -8 }, ""lookAt"": { ""x"": 50, ""y"": 1.65, ""z"": 0 } },
    { ""id"": ""F_2"", ""shape"": ""Bridge"", ""eye"": { ""x"": 40, ""y"": 1.65, ""z"": 0 }, ""lookAt"": { ""x"": 40, ""y"": 0, ""z"": 10 },
      ""from"": { ""x"": 35, ""y"": 4, ""z"": 6 }, ""to"": { ""x"": 45, ""y"": 4, ""z"": 6 }, ""width"": 1.6, ""pit"": ""Pit_B"",
      ""time"": ""night"", ""requires"": { ""nightStars"": [""Star_T""] } }
  ],
  ""pits"": [ { ""id"": ""Pit_B"", ""roomId"": ""Room_H"", ""center"": { ""x"": 40, ""y"": 0, ""z"": 8 },
               ""size"": { ""x"": 20, ""y"": 1, ""z"": 4 }, ""returnTo"": { ""x"": 40, ""y"": 0, ""z"": 4 } } ],
  ""mirrors"": [ { ""id"": ""M_1"", ""roomId"": ""Room_H"", ""position"": { ""x"": 40, ""y"": 8, ""z"": -14 }, ""tilt"": 25.67,
                  ""yawRange"": [-37.5, 37.5], ""initialYaw"": -37.5,
                  ""cranks"": [ { ""id"": ""C_1"", ""position"": { ""x"": 42, ""y"": 0.5, ""z"": -12 } } ] } ],
  ""shadowSurfaces"": [ { ""id"": ""SS_1"", ""roomId"": ""Room_H"", ""rule"": ""Shadow"", ""y"": 4, ""time"": ""day"",
                         ""area"": { ""xMin"": 31, ""xMax"": 49, ""zMin"": -6, ""zMax"": 10 } },
                       { ""id"": ""SS_N"", ""roomId"": ""Room_H"", ""rule"": ""Light"", ""y"": 3, ""time"": ""night"",
                         ""area"": { ""xMin"": 31, ""xMax"": 49, ""zMin"": -10, ""zMax"": -6 } } ],
  ""casters"": [ { ""id"": ""P1"", ""roomId"": ""Room_H"", ""center"": { ""x"": 37, ""y"": 7, ""z"": -2 }, ""size"": { ""x"": 1.6, ""y"": 6, ""z"": 1.6 } } ],
  ""nightStars"": [
    { ""id"": ""Star_T"", ""zone"": """", ""trigger"": { ""roomId"": ""Room_H"", ""center"": { ""x"": 0, ""y"": 0, ""z"": -10 }, ""size"": { ""x"": 2, ""y"": 2, ""z"": 2 } } },
    { ""id"": ""Star_S"", ""sensor"": ""Sensor_H"", ""when"": ""lit"" }
  ],
  ""nightGoal"": { ""roomId"": ""Room_H"", ""center"": { ""x"": 0, ""y"": 0, ""z"": -12 }, ""size"": { ""x"": 2, ""y"": 2, ""z"": 2 } },
  ""hints"": [ { ""on"": ""NightFall"", ""show"": ""Night"" } ]
}";

        /// <summary><see cref="Night"/> parsed but not validated, for tests that mutate it and call Validate().</summary>
        public static LevelLayout Unvalidated(string json = Night) => JsonUtility.FromJson<LevelLayout>(json);
    }
}
