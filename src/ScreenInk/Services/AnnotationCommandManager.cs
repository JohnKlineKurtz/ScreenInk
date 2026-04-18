using System.Collections.Generic;
using System.Windows;
using System.Windows.Ink;

namespace ScreenInk.Services
{
    public interface ICommand
    {
        void Execute();
        void Undo();
    }

    public class AddAnnotationCommand : ICommand
    {
        private readonly UIElement _element;
        private readonly System.Windows.Controls.Panel _canvas;

        public AddAnnotationCommand(UIElement element, System.Windows.Controls.Panel canvas)
        {
            _element = element;
            _canvas = canvas;
        }

        public void Execute()
        {
            if (!_canvas.Children.Contains(_element))
                _canvas.Children.Add(_element);
        }

        public void Undo()
        {
            if (_canvas.Children.Contains(_element))
                _canvas.Children.Remove(_element);
        }
    }

    public class RemoveAnnotationCommand : ICommand
    {
        private readonly UIElement _element;
        private readonly System.Windows.Controls.Panel _canvas;

        public RemoveAnnotationCommand(UIElement element, System.Windows.Controls.Panel canvas)
        {
            _element = element;
            _canvas = canvas;
        }

        public void Execute()
        {
            if (_canvas.Children.Contains(_element))
                _canvas.Children.Remove(_element);
        }

        public void Undo()
        {
            if (!_canvas.Children.Contains(_element))
                _canvas.Children.Add(_element);
        }
    }

    /// <summary>
    /// Snapshots the full stroke collection on construction so Execute/Undo
    /// can swap between before and after states reliably.
    /// </summary>
    public class InkStrokeCommand : ICommand
    {
        private readonly System.Windows.Controls.InkCanvas _inkCanvas;
        private readonly StrokeCollection _before;
        private readonly StrokeCollection _after;

        public InkStrokeCommand(
            System.Windows.Controls.InkCanvas inkCanvas,
            StrokeCollection before,
            StrokeCollection after)
        {
            _inkCanvas = inkCanvas;
            _before = new StrokeCollection(before);
            _after = new StrokeCollection(after);
        }

        public void Execute()
        {
            _inkCanvas.Strokes.Clear();
            foreach (var s in _after) _inkCanvas.Strokes.Add(s);
        }

        public void Undo()
        {
            _inkCanvas.Strokes.Clear();
            foreach (var s in _before) _inkCanvas.Strokes.Add(s);
        }
    }

    public class ClearAnnotationsCommand : ICommand
    {
        private readonly List<UIElement> _shapesSnapshot = new();
        private readonly System.Windows.Controls.Panel _shapeCanvas;
        private readonly System.Windows.Controls.InkCanvas _inkCanvas;
        private readonly StrokeCollection _strokesSnapshot;

        public ClearAnnotationsCommand(
            System.Windows.Controls.Panel shapeCanvas,
            System.Windows.Controls.InkCanvas inkCanvas)
        {
            _shapeCanvas = shapeCanvas;
            _inkCanvas = inkCanvas;

            // Snapshot current children
            foreach (UIElement child in _shapeCanvas.Children)
                _shapesSnapshot.Add(child);
            _strokesSnapshot = new StrokeCollection(_inkCanvas.Strokes);
        }

        public void Execute()
        {
            _shapeCanvas.Children.Clear();
            _inkCanvas.Strokes.Clear();
        }

        public void Undo()
        {
            _shapeCanvas.Children.Clear();
            foreach (var el in _shapesSnapshot)
                _shapeCanvas.Children.Add(el);

            _inkCanvas.Strokes.Clear();
            foreach (var s in _strokesSnapshot)
                _inkCanvas.Strokes.Add(s);
        }
    }

    public class AnnotationCommandManager
    {
        private readonly Stack<ICommand> _undoStack = new();
        private readonly Stack<ICommand> _redoStack = new();

        public void Execute(ICommand command)
        {
            command.Execute();
            _undoStack.Push(command);
            _redoStack.Clear();
        }

        /// <summary>
        /// Records a command that has already been applied externally (e.g. InkCanvas stroke).
        /// Does NOT call Execute() — just registers for undo/redo.
        /// </summary>
        public void RecordExternal(ICommand command)
        {
            _undoStack.Push(command);
            _redoStack.Clear();
        }

        public void Undo()
        {
            if (_undoStack.Count > 0)
            {
                var cmd = _undoStack.Pop();
                cmd.Undo();
                _redoStack.Push(cmd);
            }
        }

        public void Redo()
        {
            if (_redoStack.Count > 0)
            {
                var cmd = _redoStack.Pop();
                cmd.Execute();
                _undoStack.Push(cmd);
            }
        }

        public void ClearHistory()
        {
            _undoStack.Clear();
            _redoStack.Clear();
        }
    }
}
