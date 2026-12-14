namespace RoadCross.Interaction
{
    /// <summary>
    /// Shared interaction contract for both VR direct poke and desktop FPS close-range interact.
    /// </summary>
    public interface IPressable
    {
        bool IsPressable { get; }
        void Press();
    }
}
