using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Small chapter 5 level JSONs shared by the P1 EditMode tests (valid as written).</summary>
    internal static class Ch5TestLevels
    {
        /// <summary>
        /// Room_S: 8 m scalable room (Half / One / Double) at the origin, red door S_1 north. Room_H: 20×10×32 hall at
        /// x = 40 with a red door H_1 (south), a concealed fixed door H_2 (east) revealed by figure F_1, a bridge figure
        /// F_2 over pit Pit_B, a mirror M_1 with crank C_1, shadow surface SS_1 and caster P1.
        /// </summary>
        public const string Base = @"{
  ""levelId"": ""Ch5_T"",
  ""abilities"": { ""scale"": true },
  ""rooms"": [
    { ""roomId"": ""Room_S"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 8, ""y"": 4, ""z"": 8 }, ""ceiling"": true,
      ""scale"": { ""levels"": [""Half"", ""One"", ""Double""], ""initial"": ""One"" },
      ""doors"": [ { ""socketId"": ""S_1"", ""wall"": ""North"", ""offset"": 0, ""kind"": ""Reconfigurable"" } ] },
    { ""roomId"": ""Room_H"", ""position"": { ""x"": 40, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 20, ""y"": 10, ""z"": 32 }, ""ceiling"": true,
      ""doors"": [ { ""socketId"": ""H_1"", ""wall"": ""South"", ""offset"": 0, ""kind"": ""Reconfigurable"" },
                   { ""socketId"": ""H_2"", ""wall"": ""East"", ""offset"": 0, ""concealed"": true } ] }
  ],
  ""connections"": [ { ""a"": ""S_1"", ""b"": ""H_1"" } ],
  ""figures"": [
    { ""id"": ""F_1"", ""shape"": ""Door"", ""socket"": ""H_2"",
      ""eye"": { ""x"": 40, ""y"": 1.65, ""z"": -8 }, ""lookAt"": { ""x"": 50, ""y"": 1.65, ""z"": 0 } },
    { ""id"": ""F_2"", ""shape"": ""Bridge"", ""eye"": { ""x"": 40, ""y"": 1.65, ""z"": 0 }, ""lookAt"": { ""x"": 40, ""y"": 0, ""z"": 10 },
      ""from"": { ""x"": 35, ""y"": 4, ""z"": 6 }, ""to"": { ""x"": 45, ""y"": 4, ""z"": 6 }, ""width"": 1.6, ""pit"": ""Pit_B"" }
  ],
  ""pits"": [ { ""id"": ""Pit_B"", ""roomId"": ""Room_H"", ""center"": { ""x"": 40, ""y"": 0, ""z"": 8 },
               ""size"": { ""x"": 20, ""y"": 1, ""z"": 4 }, ""returnTo"": { ""x"": 40, ""y"": 0, ""z"": 4 } } ],
  ""mirrors"": [ { ""id"": ""M_1"", ""roomId"": ""Room_H"", ""position"": { ""x"": 40, ""y"": 8, ""z"": -14 }, ""tilt"": 25.67,
                  ""yawSteps"": [-37.5, -12.5, 12.5, 37.5], ""initial"": 0,
                  ""cranks"": [ { ""id"": ""C_1"", ""position"": { ""x"": 42, ""y"": 0.5, ""z"": -12 } } ] } ],
  ""shadowSurfaces"": [ { ""id"": ""SS_1"", ""roomId"": ""Room_H"", ""rule"": ""Shadow"", ""y"": 4,
                         ""area"": { ""xMin"": 31, ""xMax"": 49, ""zMin"": -6, ""zMax"": 10 } } ],
  ""casters"": [ { ""id"": ""P1"", ""roomId"": ""Room_H"", ""center"": { ""x"": 37, ""y"": 7, ""z"": -2 }, ""size"": { ""x"": 1.6, ""y"": 6, ""z"": 1.6 } } ]
}";

        /// <summary>The prototype's shadow hall as level data (room at the origin, so world = the prototype's room-local).</summary>
        public const string ShadowHall = @"{
  ""levelId"": ""Ch5_Hall"",
  ""rooms"": [ { ""roomId"": ""Room_H"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 20, ""y"": 16, ""z"": 32 }, ""ceiling"": true } ],
  ""mirrors"": [ { ""id"": ""M_1"", ""roomId"": ""Room_H"", ""position"": { ""x"": 0, ""y"": 7.5, ""z"": -14.5 }, ""tilt"": 25.67,
                  ""yawSteps"": [-37.5, -12.5, 12.5, 37.5], ""initial"": 0,
                  ""cranks"": [ { ""id"": ""Crank_Near"", ""position"": { ""x"": 3, ""y"": 0.5, ""z"": -10 } } ] } ],
  ""shadowSurfaces"": [ { ""id"": ""SS_1"", ""roomId"": ""Room_H"", ""y"": 4, ""area"": { ""xMin"": -10, ""xMax"": 10, ""zMin"": -16, ""zMax"": 16 } } ],
  ""casters"": [ { ""id"": ""P1"", ""roomId"": ""Room_H"", ""center"": { ""x"": -3, ""y"": 8.5, ""z"": -8.5 }, ""size"": { ""x"": 1.6, ""y"": 9, ""z"": 1.6 } },
                 { ""id"": ""P2"", ""roomId"": ""Room_H"", ""center"": { ""x"": 3.5, ""y"": 8.5, ""z"": 1 }, ""size"": { ""x"": 1.6, ""y"": 9, ""z"": 1.6 } } ]
}";

        /// <summary><see cref="Base"/> parsed but not validated, for tests that mutate it and call Validate().</summary>
        public static LevelLayout Unvalidated(string json = Base) => JsonUtility.FromJson<LevelLayout>(json);
    }
}
