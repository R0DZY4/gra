// Kamera strategiczna: patrzy z góry na punkt na ziemi i krąży wokół niego.
// Sterowanie: WASD/strzałki przesuwają, Q/E lub środkowy przycisk myszy obracają, kółko przybliża.
// Kamera działa w czasie rzeczywistym, więc porusza się także podczas pauzy.
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Osada.View
{
    public sealed class CameraController : MonoBehaviour
    {
        [SerializeField] float panSpeed = 0.9f;        // jaka część odległości na sekundę
        [SerializeField] float rotateSpeed = 90f;      // stopnie na sekundę (Q/E)
        [SerializeField] float mouseRotateSpeed = 0.25f;
        [SerializeField] float minDistance = 15f;
        [SerializeField] float maxDistance = 1500f;
        [SerializeField] float minPitch = 25f;
        [SerializeField] float maxPitch = 85f;

        Vector3 focus;
        float yaw;
        float pitch = 50f;
        float distance = 180f;
        float mapSize = 1000f;
        Func<float, float, float> groundHeight = (x, z) => 0f;
        Camera cachedCamera;

        public Camera Camera => cachedCamera != null ? cachedCamera : cachedCamera = GetComponent<Camera>();

        // Ustawia kamerę nad nową mapą. groundHeight podaje wysokość terenu w punkcie (x, z).
        public void Setup(float mapSizeMeters, Func<float, float, float> heightAt, Vector3 startFocus)
        {
            mapSize = mapSizeMeters;
            groundHeight = heightAt;
            focus = startFocus;
            yaw = 0f;
            pitch = 50f;
            distance = 180f;
        }

        void LateUpdate()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            float dt = Time.unscaledDeltaTime;

            if (keyboard != null)
            {
                var move = Vector2.zero;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1;
                float boost = keyboard.leftShiftKey.isPressed ? 2.5f : 1f;
                var flatRotation = Quaternion.Euler(0, yaw, 0);
                Vector3 delta = flatRotation * new Vector3(move.x, 0, move.y);
                focus += delta * (distance * panSpeed * boost * dt);

                if (keyboard.qKey.isPressed) yaw += rotateSpeed * dt;
                if (keyboard.eKey.isPressed) yaw -= rotateSpeed * dt;
            }

            if (mouse != null)
            {
                if (mouse.middleButton.isPressed)
                {
                    Vector2 d = mouse.delta.ReadValue();
                    yaw += d.x * mouseRotateSpeed;
                    pitch -= d.y * mouseRotateSpeed;
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll != 0)
                    distance *= scroll > 0 ? 0.88f : 1.12f;
            }

            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
            focus.x = Mathf.Clamp(focus.x, 0, mapSize);
            focus.z = Mathf.Clamp(focus.z, 0, mapSize);
            focus.y = groundHeight(focus.x, focus.z);

            var rotation = Quaternion.Euler(pitch, yaw, 0);
            Vector3 position = focus - rotation * Vector3.forward * distance;
            // Kamera nie może wejść pod ziemię (np. przy górach).
            float minY = groundHeight(position.x, position.z) + 3f;
            if (position.y < minY)
                position.y = minY;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        }
    }
}
