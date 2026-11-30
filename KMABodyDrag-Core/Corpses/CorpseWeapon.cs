//====================[ Imports ]====================
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using EFT.Interactive;
using UnityEngine;

namespace KMABodyDrag.Corpses
{
    //====================[ CorpseWeapon ]====================
    // The weapon a corpse died holding. It is not on the skeleton: it is a scene object of its own, jointed to the body, and once
    // that joint is cleared (by EFT's corpse cycle, or by the take) it stays where it lies with its colliders on, and the dragged
    // body snags on it. So while this peer has the body, the weapon is back in its right hand, gripped as EFT first hangs it there
    // (CorpseRagdoll.AttachWeapon), with its colliders off. Drop gives it its parent and colliders back, where the hand left it.
    internal static class CorpseWeapon
    {
        //====================[ Tuning ]====================
        // A weapon found further from the hand than this (m) is not lying with the body any more: left alone.
        private const float MaxReach = 2f;

        //====================[ Weapon ]====================
        internal sealed class Weapon
        {
            private readonly Transform _weapon;
            private Transform _hand;
            private readonly List<Collider> _disabled = new List<Collider>();
            private Transform _parentWas;
            private bool _carried;

            public Weapon(Transform weapon) => _weapon = weapon;

            public bool Carry(Transform hand)
            {
                if (_carried) return true;
                if (_weapon == null || hand == null || !_weapon.gameObject.activeInHierarchy) return false;
                if ((_weapon.position - hand.position).sqrMagnitude > MaxReach * MaxReach) return false;
                var links = _weapon.GetComponentInChildren<TransformLinks>();
                var grip = links != null ? links.GetTransform(ECharacterWeaponBones.weapon_R_IK_marker) : null;
                if (grip == null) return false;

                foreach (var collider in _weapon.GetComponentsInChildren<Collider>())
                {
                    if (!collider.enabled) continue;
                    collider.enabled = false;
                    _disabled.Add(collider);
                }
                // The grip marker onto the palm.
                Quaternion turn = hand.rotation * Quaternion.Inverse(grip.rotation);
                _weapon.rotation = turn * _weapon.rotation;
                _weapon.position += hand.position - grip.position;
                _parentWas = _weapon.parent;
                _hand = hand;
                _weapon.SetParent(hand, true);
                _carried = true;
                return true;
            }

            public void Drop()
            {
                if (!_carried) return;
                _carried = false;
                // Moved off the hand by something else (back in the pool): no longer this mod's to touch.
                if (_weapon != null && _weapon.parent == _hand)
                {
                    _weapon.SetParent(_parentWas, true);
                    foreach (var collider in _disabled)
                        if (collider != null) collider.enabled = true;
                }
                _disabled.Clear();
            }
        }

        //====================[ State ]====================
        private static readonly ConditionalWeakTable<CorpseRagdoll, Weapon> _weapons = new ConditionalWeakTable<CorpseRagdoll, Weapon>();

        //====================[ Record ]====================
        // At death: the only time the game says which object is this corpse's weapon.
        public static void Record(CorpseRagdoll ragdoll, Rigidbody weaponBody)
        {
            if (ragdoll == null || weaponBody == null) return;
            Forget(ragdoll);
            _weapons.Add(ragdoll, new Weapon(weaponBody.transform));
        }

        // Looted off the body: the object goes back to the game's pool, so it is dropped now and never touched again.
        public static void Forget(CorpseRagdoll ragdoll)
        {
            if (ragdoll == null || !_weapons.TryGetValue(ragdoll, out var weapon)) return;
            weapon.Drop();
            _weapons.Remove(ragdoll);
        }

        //====================[ Carry ]====================
        // Null when the corpse has no weapon to carry.
        public static Weapon Carry(CorpseRagdoll ragdoll, Transform hand) =>
            ragdoll != null && _weapons.TryGetValue(ragdoll, out var weapon) && weapon.Carry(hand) ? weapon : null;
    }
}
