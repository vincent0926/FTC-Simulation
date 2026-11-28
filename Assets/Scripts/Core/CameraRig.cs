using UnityEngine;
using UnityEngine.InputSystem;

namespace FtcSim
{
    // 相機(自 FRC 版 CameraRig.cs 移植,改成 FTC 場地:原點在場地中心、牆內 ±1.79 m)。
    // V 切換:跟隨 → 駕駛站 → 正上方 → 俯瞰。Orbit = true 時是選單背景的緩慢環繞。
    // FRC 版用 C 切換;FTC 鍵盤對應裡 C = right_trigger,所以改用 V。拿掉 FRC 的除錯視角 3/4/5 與紅藍站位判斷(階段 1 只有紅方)。
    public class CameraRig : MonoBehaviour
    {
        public Transform Target;
        public bool Orbit;
        public int Mode = 1;
        public Alliance DriverAlliance = Alliance.Red;
        Vector3 velPos;
        float chaseYaw; bool chaseInit;
        float orbitT;

        public string ModeName => Mode == 0 ? Loc.T("cam.overview") : Mode == 1 ? Loc.T("cam.chase") : Mode == 6 ? Loc.T("cam.driver") : Loc.T("cam.top");
        static readonly int[] Cycle = { 1, 6, 2, 0 };   // 跟隨 → 駕駛站 → 正上方 → 俯瞰

        void Update()
        {
            var kb = Keyboard.current;
            if (!Orbit && !MenuSystem.Blocking && kb != null && kb.vKey.wasPressedThisFrame)
                Mode = Cycle[(System.Array.IndexOf(Cycle, Mode) + 1) % Cycle.Length];
        }

        void LateUpdate()
        {
            float s = DriverAlliance == Alliance.Red ? 1f : -1f;   // 駕駛站在 -X(紅)或 +X(藍)
            if (Orbit || Target == null)
            {
                orbitT += Time.unscaledDeltaTime * 0.12f;
                Vector3 c = new Vector3(0f, 0.3f, 0f);
                Vector3 p = c + new Vector3(Mathf.Cos(orbitT) * 4.6f, 2.8f, Mathf.Sin(orbitT) * 4.6f);
                transform.position = p;
                transform.rotation = Quaternion.LookRotation(c - p, Vector3.up);
                return;
            }

            Vector3 pos; Quaternion rot;
            if (Mode == 0)
            {
                // 觀眾席俯瞰全場(觀眾在 -Z)
                pos = new Vector3(0f, 4.2f, -4.4f);
                rot = Quaternion.LookRotation(new Vector3(0f, 0f, -0.2f) - pos, Vector3.up);
            }
            else if (Mode == 1)
            {
                // 車尾上方、跟著車頭轉(航向平滑,原地快速旋轉時鏡頭不會亂甩)
                float targetYaw = Target.eulerAngles.y;   // 機器人車頭 = transform.forward
                chaseYaw = chaseInit ? Mathf.LerpAngle(chaseYaw, targetYaw, 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime)) : targetYaw;
                chaseInit = true;
                Vector3 fwdC = Quaternion.Euler(0f, chaseYaw, 0f) * Vector3.forward;
                pos = Target.position - fwdC * 1.3f + Vector3.up * 1.25f;
                // 鏡頭碰撞:車和鏡頭之間有場地物件(HIVE 支架等)時,把鏡頭拉近到擋住物的前面
                Vector3 org = Target.position + Vector3.up * 0.3f;
                Vector3 toCam = pos - org; float dCam = toCam.magnitude;
                var hits = Physics.SphereCastAll(org, 0.08f, toCam / dCam, dCam, ~0, QueryTriggerInteraction.Ignore);
                float nearest = dCam;
                foreach (var h in hits)
                {
                    if (h.collider.transform.IsChildOf(Target) || h.collider.GetComponentInParent<GamePiece>() != null) continue;
                    if (h.collider.attachedRigidbody != null && h.collider.attachedRigidbody.GetComponent<Hive>() != null) continue;
                    if (h.distance > 0.05f) nearest = Mathf.Min(nearest, h.distance);
                }
                if (nearest < dCam) pos = org + toCam / dCam * Mathf.Max(0.5f, nearest - 0.08f) + Vector3.up * 0.4f;
                rot = Quaternion.LookRotation(Target.position + fwdC * 0.5f - pos, Vector3.up);
            }
            else if (Mode == 6)
            {
                // 駕駛站視角:站在自己聯盟牆後、駕駛眼睛高度(約 1.7 m),跟著機器人轉頭
                pos = new Vector3(-s * (FieldCad.AllianceAreaInnerX + 0.6f), 1.7f, 0f);
                Vector3 look = Target.position - pos; look.y = Mathf.Min(look.y, -0.6f);
                rot = Quaternion.LookRotation(look, Vector3.up);
            }
            else
            {
                // 正上方:畫面上方 = 遠離駕駛站(紅方 +X),跟著機器人但限制在場地內
                float lim = 0.6f;
                pos = new Vector3(Mathf.Clamp(Target.position.x, -lim, lim), 4.6f, Mathf.Clamp(Target.position.z, -lim, lim));
                rot = Quaternion.LookRotation(Vector3.down, s * Vector3.right);
            }
            transform.position = Vector3.SmoothDamp(transform.position, pos, ref velPos, 0.12f, Mathf.Infinity, Time.unscaledDeltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, 8f * Time.unscaledDeltaTime);
        }
    }
}
