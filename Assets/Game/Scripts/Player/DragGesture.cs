/*---------------------------
| File: DragGesture.cs
| Author: Chandler Mays
----------------------------*/
using UnityEngine;
//---------------------------------

namespace PolyQuest.Player
{
    /* ---------------------------------------------------------------------------------------------
     * Role: Tells a click from a drag for one mouse button.                                       *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - Tracks one press from button down to button up.                                      *
     *      - Becomes a drag once the cursor moves past a pixel threshold, and stays one.          *
     *      - Reports a click when the button is released without having become a drag.            *
     * ------------------------------------------------------------------------------------------- */
    public class DragGesture
    {
        public enum State
        {
            kIdle,
            kPressed,
            kDragging
        }

        public State Current { get; private set; } = State.kIdle;
        public bool IsDragging => Current == State.kDragging;
        public Vector2 PressPosition { get; private set; }

        /*-------------------------------------------------------------------
        | --- Press: The button went down at a screen position (pixels) --- |
        -------------------------------------------------------------------*/
        public void Press(Vector2 screenPosition)
        {
            PressPosition = screenPosition;
            Current = State.kPressed;
        }

        /*-----------------------------------------------------------------------------------------------
        | --- Move: The cursor is at a position; returns true on the frame the press becomes a drag --- |
        -----------------------------------------------------------------------------------------------*/
        public bool Move(Vector2 screenPosition, float thresholdPixels)
        {
            if (Current != State.kPressed)
                return false;
            if ((screenPosition - PressPosition).sqrMagnitude <= thresholdPixels * thresholdPixels)
                return false;

            Current = State.kDragging;
            return true;
        }

        /*----------------------------------------------------------------------------
        | --- ForceDrag: A held press becomes a drag at once (both buttons held) --- |
        ----------------------------------------------------------------------------*/
        public void ForceDrag()
        {
            if (Current == State.kPressed)
                Current = State.kDragging;
        }

        /*----------------------------------------------------------------------------
        | --- Release: The button came up; returns true if the press was a click --- |
        ----------------------------------------------------------------------------*/
        public bool Release()
        {
            bool wasClick = Current == State.kPressed;
            Current = State.kIdle;
            return wasClick;
        }

        /*-------------------------------------------------------------
        | --- Cancel: Forgets the press without reporting a click --- |
        -------------------------------------------------------------*/
        public void Cancel()
        {
            Current = State.kIdle;
        }
    }
}