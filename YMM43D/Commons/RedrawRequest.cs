using YukkuriMovieMaker.UndoRedo;

namespace YMM43D.Commons
{
    internal sealed class RedrawRequest : IUndoRedoCommandBase
    {
        public static RedrawRequest Instance { get; } = new();

        public bool IsAction => false;

        public bool IsEmpty => true;

        public bool CanConnect(IUndoRedoCommandBase command) => false;

        public IUndoRedoCommandBase Connect(IUndoRedoCommandBase command) => command;
    }
}
