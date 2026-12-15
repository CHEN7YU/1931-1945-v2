using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed partial class NanjingFirefight
    {
        private static readonly float[] BraceReaches = { 0.62f, 0.76f, 0.9f };
        private Vector3 braceContact, braceOrigin;
        private float braceYaw, bracePitch, braceBlend, braceSightOffset;
        private string equipmentNotice;
        private float equipmentNoticeUntil;

        public bool IsBraced { get; private set; }
        internal float ViewEyeOffset => braceSightOffset * braceBlend;

        internal void ToggleBrace(bool moving, float yaw, float pitch)
        {
            if (!playing || Health == 0) return;
            if (IsBraced)
            {
                IsBraced = false;
                return;
            }
            if (moving || mortarSelected)
            {
                ShowEquipmentNotice("先停步並收起迫擊炮，再靠近掩體架槍");
                return;
            }
            Vector3 feet = player.transform.position;
            Vector3 eye = feet + Vector3.up * NanjingRouteStudy.StandingEyeHeight;
            float best = float.PositiveInfinity;
            foreach (float reach in BraceReaches)
            {
                Vector3 top = eye + player.transform.forward * reach + Vector3.up * 0.15f;
                if (!Physics.Raycast(top, Vector3.down, out RaycastHit hit, 0.9f, World, QueryTriggerInteraction.Ignore) ||
                    hit.normal.y < 0.7f ||
                    Physics.Linecast(eye, hit.point + Vector3.up * 0.16f, World, QueryTriggerInteraction.Ignore))
                    continue;
                float offset = hit.point.y + 0.16f - eye.y;
                if (Mathf.Abs(offset) > 0.5f || Mathf.Abs(offset) >= best) continue;
                best = Mathf.Abs(offset);
                braceContact = hit.point;
                braceSightOffset = offset;
            }
            if (float.IsPositiveInfinity(best))
            {
                ShowEquipmentNotice("沒有合適支撐面：靠近矮牆、沙袋或窗台");
                return;
            }
            braceOrigin = feet;
            (braceYaw, bracePitch) = (yaw, pitch);
            IsBraced = true;
            equipmentNoticeUntil = 0;
        }

        internal void UpdateBrace(bool moving, float seconds, ref float yaw, ref float pitch)
        {
            if (IsBraced && (moving || mortarSelected || (player.transform.position - braceOrigin).sqrMagnitude > 0.08f * 0.08f ||
                !Physics.Raycast(braceContact + Vector3.up * 0.15f, Vector3.down, out RaycastHit contact,
                    0.3f, World, QueryTriggerInteraction.Ignore) ||
                contact.normal.y < 0.7f || Mathf.Abs(contact.point.y - braceContact.y) > 0.04f))
                IsBraced = false;
            braceBlend = Mathf.MoveTowards(braceBlend, IsBraced ? 1f : 0f, seconds / 0.2f);
            if (!IsBraced) return;
            yaw = Mathf.Repeat(braceYaw + Mathf.Clamp(Mathf.DeltaAngle(braceYaw, yaw), -36f, 36f), 360f);
            pitch = Mathf.Clamp(pitch, bracePitch - 20f, bracePitch + 20f);
        }

        private void ShowEquipmentNotice(string message)
        {
            equipmentNotice = message;
            equipmentNoticeUntil = clock + 1.6f;
        }
    }
}
