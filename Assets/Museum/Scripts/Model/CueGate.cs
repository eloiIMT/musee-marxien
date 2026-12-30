namespace VirtualMuseum.App
{
    /// <summary>
    /// One action = one cue. A single press can raise several events in the same instant (a click on a room selects it AND
    /// grabs it, a button both clicks and creates something): for each hand, a cue yields to one as important or more
    /// (<see cref="CueSpec.weight"/>) played less than its own <see cref="CueSpec.interval"/> ago.
    /// So the caller plays the most precise cue first and the generic one last.
    /// </summary>
    public sealed class CueGate
    {
        float lastTime = float.NegativeInfinity;
        int lastWeight;

        public bool Allow(CueSpec cue, float now)
        {
            if (now - lastTime < cue.interval && lastWeight >= cue.weight) return false;
            lastTime = now;
            lastWeight = cue.weight;
            return true;
        }
    }
}
