using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

namespace CardGame.WhiteTide
{
    // Both stages use 1920 x 1080 design units. The rooms convert back to the authored
    // floor coordinates only at collision checks, arrival tests and the player transform.
    internal static class TideControls
    {
        internal const float Arrival = 14f;
        internal static float Delta => Min(.06667f,Time.captureDeltaTime>0?Time.captureDeltaTime:Time.unscaledDeltaTime);

        internal static Vector2 ReadPointer(ref bool useTouch, Vector2 previous,
            out bool pressed,out bool released,out bool right)
        {
            var mouse=Mouse.current;
            var touch=Touchscreen.current;
            pressed=released=right=false;
            bool finger=touch!=null && (touch.primaryTouch.press.isPressed||touch.primaryTouch.press.wasReleasedThisFrame);
            if(finger)useTouch=true;
            else if(mouse!=null&&(mouse.delta.ReadValue().sqrMagnitude>.1f||mouse.leftButton.isPressed))useTouch=false;
            Vector2 point;
            if(useTouch&&finger)
            {
                point=touch.primaryTouch.position.ReadValue();
                pressed=touch.primaryTouch.press.wasPressedThisFrame;
                released=touch.primaryTouch.press.wasReleasedThisFrame;
            }
            else if(mouse!=null&&!useTouch)
            {
                point=mouse.position.ReadValue();
                pressed=mouse.leftButton.wasPressedThisFrame;
                released=mouse.leftButton.wasReleasedThisFrame;
                right=mouse.rightButton.wasPressedThisFrame;
            }
            else return previous;
            var screen=new Vector2(Screen.width,Screen.height);
            return (point-screen*.5f)/Max(.001f,Min(screen.x/1920,screen.y/1080));
        }

        internal static Vector2 Direction(Keyboard k, out bool run)
        {
            Vector2 d=default;
            run=k!=null && k.shiftKey.isPressed;
            if(k==null)return d;
            if(k.aKey.isPressed||k.leftArrowKey.isPressed)d.x--;
            if(k.dKey.isPressed||k.rightArrowKey.isPressed)d.x++;
            if(k.sKey.isPressed||k.downArrowKey.isPressed)d.y--;
            if(k.wKey.isPressed||k.upArrowKey.isPressed)d.y++;
            return d;
        }

        internal static Vector2 Drive(Vector2 speed, Vector2 direction, bool travelling, bool run, float dt)
        {
            float velocity=travelling ? Min(496f,direction.magnitude*7.5f) : run ? 565f : 338f;
            Vector2 target=direction.normalized*velocity;
            if(!travelling)target.y*=.65f;
            return Vector2.MoveTowards(speed,target,dt*2860);
        }

        internal static int Face(int previous, float horizontal) =>
            Abs(horizontal)>21 ? (horizontal>0?1:-1) : previous;
    }
}
