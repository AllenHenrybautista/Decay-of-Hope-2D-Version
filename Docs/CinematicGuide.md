# Hope of Decay | Directing a cutscene

## Try the Hunter reveal

1. Open **Assets/Scenes/First Light.unity** in Unity. Expand **Mechanics → Cinematics → CS_02_HunterReveal**.
2. Select **HunterPath**. In Scene view, drag a numbered handle to change where the Hunter walks. Use the Inspector to set a wait in seconds or change facing at that point. Positions are world coordinates. Use Undo to revert a move.
3. Select **CS_02_HunterReveal**. In the Inspector select **03 Move**. Adjust **Speed** or **Run**. **Snap To First** places the Hunter at point 1 before it starts moving. With this off, movement starts from the actor's live position.
4. Select a **Camera** row. Drag the camera frame in Scene view to change the offset without moving the actor. Smaller **Zoom** values frame more tightly. **Duration** is in seconds. **Easing** controls the rate of travel.
5. Save edits before entering Play Mode. Press Esc to skip the opening. While gameplay is active and the pack is closed, select the reveal again and click **Test selected** or **Preview all**. Use **Stop** to end a test. Testing restores camera and actor positions, ignores story events and does not mark the encounter played. Changes made during Play Mode are temporary.

## Build a new sequence

Create a child under **Mechanics → Cinematics**. Add **Cinematic Sequence** and drag **Mechanics → GameManager** into **Director**. Reuse its Cutscene Director, camera, audio source and dialogue box. Use **+** to add actions. Drag rows to reorder them. The selected row exposes its fields below the list.

- **Camera** moves and zooms toward a target over time. With no target it moves relative to the current shot. Use an empty Transform as a fixed camera marker.
- **Move** uses a Cinematic Actor and Cinematic Waypoint Path. Add a path to a child object, then use **Add waypoint**. A run multiplies movement speed by 1.5. Check that paths clear walls. Scripted movement follows the authored route without navigation or collision avoidance.
- **Face** and **Animation** use the actor's existing Animator. Select a base-layer state from the dropdown. A loop needs a finite duration. Assign a Run State when dedicated running art is ready. Otherwise running uses faster walking.
- **Dialogue** controls speaker, line, reveal speed and automatic advance. Zero characters per second reveals immediately. Zero auto-advance waits for E, Enter or a click. The first press completes an unfinished line. Esc skips a skippable sequence.
- **Sound**, **Shake**, **Fade** and **Wait** control presentation. Fade opacity 1 is black and 0 is clear. The director clears fades at the end.
- **Event** invokes Inspector UnityEvents. Use **On Start** and **On Complete** on individual actions or on the whole sequence. Arrival runs after reaching a waypoint, then its wait and leaving event run.
- **Parallel** starts the next action without waiting. For a pan with simultaneous speech, enable Parallel on Camera and leave it off on Dialogue. Use **Join** to wait for outstanding actions. Two moves on one actor or two camera moves serialize automatically.

## Fire the sequence

Use **CinematicSequence.Play** from a UnityEvent, or add **Cinematic Trigger** to a separate GameObject. Choose Scene Start, Player Enter with a 2D trigger collider, Pickup with a WorldPickup reference, or Manual with **Fire**. For Pickup, leave the trigger object active after the pickup disappears. First Light uses FirstLevel to trigger its three sequences and handle mission outcomes.

**Play Once** lasts until the scene reloads. Skipping moves actors to their last scripted destinations, stops cinematic audio and restores gameplay. Skipped per-action events do not run. Put required progression in sequence **On Complete**, which runs on completion and skip. Use **On Skipped** for skip-only cleanup. Keep actions safe to interrupt and avoid irreversible effects in camera or movement events.
