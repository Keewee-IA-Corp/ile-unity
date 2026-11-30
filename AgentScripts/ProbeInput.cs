using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
var orbit = Object.FindAnyObjectByType<OrbitCamera>();
float d0 = orbit.distance;
// 3 crans de molette vers l'avant (zoom avant)
for (int i = 0; i < 3; i++) { InputSystem.QueueStateEvent(Mouse.current, new MouseState { scroll = new Vector2(0, 120) }); InputSystem.Update(); await Wait.Until(() => true); int f = Time.frameCount; await Wait.Until(() => Time.frameCount > f + 1); }
float d1 = orbit.distance;
// glisser clic gauche vers le bas de 200 px sur plusieurs images : le pitch doit être borné
float p0 = orbit.pitch;
for (int i = 0; i < 10; i++) { InputSystem.QueueStateEvent(Mouse.current, new MouseState { delta = new Vector2(0, 200), buttons = 1 }); InputSystem.Update(); int f = Time.frameCount; await Wait.Until(() => Time.frameCount > f + 1); }
InputSystem.QueueStateEvent(Mouse.current, new MouseState()); InputSystem.Update();
float p1 = orbit.pitch;
// zoom extrême pour vérifier les bornes
orbit.distance = 1000f; orbit.pitch = -90f;
{ int f = Time.frameCount; await Wait.Until(() => Time.frameCount > f + 120); }
var cy = Camera.main.transform.position.y;
return $"zoom {d0}->{d1} | pitch {p0:F1}->{p1:F1} | bornes: dist={orbit.distance} pitch={orbit.pitch} camY={cy:F2}";
