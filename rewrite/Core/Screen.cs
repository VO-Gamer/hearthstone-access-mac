using System.Collections.Generic;

namespace HearthstoneAccess.Core
{
    // One mode of the game the mod makes accessible (a match, the play menu...). The driver picks the active
    // screen from game state each frame and routes keys to it.
    public interface IScreen
    {
        string Name { get; }

        // Called when the screen becomes active; should say where the player is
        void Enter();

        void Leave();

        // Every frame while active: refresh the snapshot if the game changed, verify pending actions
        void Tick(float now);

        // A key for this screen; true if used
        bool Handle(KeyPress key);

        // F1
        string Help();
    }
}
