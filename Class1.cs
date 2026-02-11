using System;
using System.Collections.Generic;
using UnityEngine;
using TLDLoader;

namespace ForceEngineMod
{
    public class ForceEngine : Mod
    {
        public override string ID => "ForceEngine_Lite_v17";
        public override string Name => "Hız ve Süspansiyon";
        public override string Author => "Gemini";
        public override string Version => "17.0";

        // --- PENCERE ---
        private bool showMenu = false;
        private Rect windowRect = new Rect(20, 20, 300, 400);

        // --- AYARLAR ---
        private bool modActive = true;

        // Hız
        private float speedPower = 3000f;

        // Hidrolik
        private float frontHeight = 0.4f;
        private float rearHeight = 0.4f;
        private float tireGrip = 3.0f; // Lastik tutuşu (Patiye düşmesin diye)

        // --- TUŞLAR ---
        private KeyCode KeyFrontUp = KeyCode.UpArrow;
        private KeyCode KeyFrontDown = KeyCode.DownArrow;
        private KeyCode KeyRearUp = KeyCode.RightArrow;
        private KeyCode KeyRearDown = KeyCode.LeftArrow;

        // --- ÖNBELLEK ---
        private Transform currentCarRoot;
        private List<WheelCollider> frontWheels = new List<WheelCollider>();
        private List<WheelCollider> rearWheels = new List<WheelCollider>();
        private bool isSetup = false;

        public override void OnGUI()
        {
            if (modActive && IsPlayerInCar())
            {
                // Sol üstte sadece yükseklik bilgisi
                GUI.Box(new Rect(20, 60, 200, 50),
                    $"ÖN: %{frontHeight * 100:F0}\nARKA: %{rearHeight * 100:F0}");
            }

            if (showMenu)
            {
                windowRect = GUI.Window(999, windowRect, DrawWindow, "SÜSPANSİYON & HIZ");
            }
        }

        void DrawWindow(int id)
        {
            GUILayout.BeginVertical();

            if (GUILayout.Button("MOD DURUMU: " + (modActive ? "AÇIK" : "KAPALI")))
                modActive = !modActive;

            GUILayout.Space(15);

            // --- HIZ ---
            GUI.color = Color.yellow;
            GUILayout.Label($"HIZ GÜCÜ: {speedPower:F0}");
            speedPower = GUILayout.HorizontalSlider(speedPower, 0f, 10000f);
            GUI.color = Color.white;

            GUILayout.Space(15);

            // --- HİDROLİK ---
            GUI.color = Color.green;
            GUILayout.Label("--- SÜSPANSİYON ---");
            GUI.color = Color.white;

            GUILayout.Label($"Ön Yükseklik: {frontHeight:F2}");
            frontHeight = GUILayout.HorizontalSlider(frontHeight, 0.1f, 1.5f);

            GUILayout.Label($"Arka Yükseklik: {rearHeight:F2}");
            rearHeight = GUILayout.HorizontalSlider(rearHeight, 0.1f, 1.5f);

            if (GUILayout.Button("Süspansiyonu Sıfırla"))
            {
                frontHeight = 0.35f;
                rearHeight = 0.35f;
            }

            GUILayout.Space(10);
            GUILayout.Label("Klavye: Yön Tuşları (Oklar)");

            // --- TUTUŞ ---
            GUILayout.Space(15);
            GUILayout.Label($"Lastik Tutuşu: {tireGrip:F1}");
            tireGrip = GUILayout.HorizontalSlider(tireGrip, 1f, 5f);
            GUILayout.Label("(Pati çekiyorsa arttır)");

            GUILayout.EndVertical();
            GUI.DragWindow();
        }

        public override void Update()
        {
            if (Input.GetKeyDown(KeyCode.N)) showMenu = !showMenu;

            if (!modActive || !IsPlayerInCar())
            {
                isSetup = false;
                return;
            }

            Transform carRoot = mainscript.M.player.transform.root;

            // Araba kurulumu
            if (!isSetup || currentCarRoot != carRoot)
            {
                SetupCar(carRoot);
            }

            // 1. Ok tuşlarını dinle
            HandleHydraulicInput();

            // 2. Süspansiyonu uygula
            ApplySuspension();

            // 3. Hızı uygula
            ApplySpeed(carRoot);
        }

        private void SetupCar(Transform carRoot)
        {
            try
            {
                currentCarRoot = carRoot;
                frontWheels.Clear();
                rearWheels.Clear();

                WheelCollider[] wheels = carRoot.GetComponentsInChildren<WheelCollider>();
                if (wheels.Length == 0) return;

                float avgZ = 0f;
                foreach (var w in wheels) avgZ += w.transform.localPosition.z;
                avgZ /= wheels.Length;

                foreach (var w in wheels)
                {
                    if (w.transform.localPosition.z > avgZ) frontWheels.Add(w);
                    else rearWheels.Add(w);
                }
                isSetup = true;
            }
            catch { }
        }

        private void HandleHydraulicInput()
        {
            float speed = 1.5f * Time.deltaTime; // İndirme kaldırma hızı

            if (Input.GetKey(KeyFrontUp)) frontHeight = Mathf.Clamp(frontHeight + speed, 0.1f, 1.5f);
            if (Input.GetKey(KeyFrontDown)) frontHeight = Mathf.Clamp(frontHeight - speed, 0.1f, 1.5f);

            if (Input.GetKey(KeyRearUp)) rearHeight = Mathf.Clamp(rearHeight + speed, 0.1f, 1.5f);
            if (Input.GetKey(KeyRearDown)) rearHeight = Mathf.Clamp(rearHeight - speed, 0.1f, 1.5f);
        }

        private void ApplySuspension()
        {
            if (!isSetup) return;
            foreach (var w in frontWheels) ApplySuspensionToWheel(w, frontHeight);
            foreach (var w in rearWheels) ApplySuspensionToWheel(w, rearHeight);
        }

        private void ApplySuspensionToWheel(WheelCollider w, float height)
        {
            // Sadece yükseklik ve sertlik ayarı
            w.suspensionDistance = height;

            JointSpring js = w.suspensionSpring;
            js.spring = 40000f; // Sert yay (Zıplaması için)
            js.damper = 3000f;  // Sönümleme
            js.targetPosition = 0.5f;
            w.suspensionSpring = js;

            // Lastik tutuşu (Hızlanabilmek için şart)
            WheelFrictionCurve f = w.forwardFriction;
            f.stiffness = tireGrip;
            w.forwardFriction = f;

            // Yanal tutuş
            WheelFrictionCurve s = w.sidewaysFriction;
            s.stiffness = tireGrip;
            w.sidewaysFriction = s;
        }

        private void ApplySpeed(Transform carRoot)
        {
            Rigidbody carRb = carRoot.GetComponent<Rigidbody>();
            if (carRb == null) return;

            // Raycast mesafesi araba yüksekliğine göre artmalı
            float checkDist = 2.0f + Mathf.Max(frontHeight, rearHeight);
            bool grounded = Physics.Raycast(carRoot.position + Vector3.up, -Vector3.up, checkDist);

            // Sadece W ve Yerdeyken itiş gücü uygula
            if (Input.GetKey(KeyCode.W) && grounded)
            {
                carRb.AddForce(carRoot.forward * speedPower * Time.deltaTime, ForceMode.Acceleration);
            }
        }

        private bool IsPlayerInCar()
        {
            if (mainscript.M == null || mainscript.M.player == null) return false;
            return mainscript.M.player.transform.parent != null;
        }
    }
}