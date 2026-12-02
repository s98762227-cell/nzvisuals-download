// Заглушка WeaponRuntime.cs для сборки против НАШИХ заглушек: настоящий WeaponRuntime использует Unity-визуал и события игры,
// их проверяет только компиляция против настоящей Assembly-CSharp.dll (tools/compile-check/real).
using System.Collections.Generic;
using UnityEngine;
namespace Mod
{
    public class NezerkoWeapon : MonoBehaviour
    {
        public static int Inits;
        public static List<KeyValuePair<GameObject, WeaponKind>> Attached = new List<KeyValuePair<GameObject, WeaponKind>>();
        public static void Init() { Inits++; }
        public static void Attach(GameObject instance, WeaponKind kind) { Attached.Add(new KeyValuePair<GameObject, WeaponKind>(instance, kind)); }
    }
}
