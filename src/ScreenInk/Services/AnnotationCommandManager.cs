using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using Panel = System.Windows.Controls.Panel;

namespace ScreenInk.Services
{
    public interface ICommand
    {
        void Execute();
        void Undo();
    }

    public sealed class DelegateCommand : ICommand
    {
        private readonly Action _execute;
        private readonly Action _undo;

        public DelegateCommand(Action execute, Action undo)
        {
            _execute = execute;
            _undo = undo;
        }

        public void Execute() => _execute();
        public void Undo() => _undo();
    }

    public class AddAnnotationCommand : ICommand
    {
        private readonly UIElement _element;
        private readonly Panel _canvas;

        public AddAnnotationCommand(UIElement element, Panel canvas)
        {
            _element = element;
            _canvas = canvas;
        }

        public void Execute()
        {
            if (_element is FrameworkElement frameworkElement)
                frameworkElement.Opacity = 1.0;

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
        private readonly Panel _canvas;

        public RemoveAnnotationCommand(UIElement element, Panel canvas)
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

    public class AddAnnotationsCommand : ICommand
    {
        private readonly List<(UIElement Element, Panel Canvas)> _items;

        public AddAnnotationsCommand(IEnumerable<(UIElement Element, Panel Canvas)> items)
        {
            _items = new List<(UIElement Element, Panel Canvas)>(items);
        }

        public void Execute()
        {
            foreach (var (element, canvas) in _items)
            {
                if (element is FrameworkElement frameworkElement)
                    frameworkElement.Opacity = 1.0;

                if (!canvas.Children.Contains(element))
                    canvas.Children.Add(element);
            }
        }

        public void Undo()
        {
            foreach (var (element, canvas) in _items)
            {
                if (canvas.Children.Contains(element))
                    canvas.Children.Remove(element);
            }
        }
    }

    public class RemoveAnnotationsCommand : ICommand
    {
        private readonly List<(UIElement Element, Panel Canvas)> _items;

        public RemoveAnnotationsCommand(IEnumerable<(UIElement Element, Panel Canvas)> items)
        {
            _items = new List<(UIElement Element, Panel Canvas)>(items);
        }

        public void Execute()
        {
            foreach (var (element, canvas) in _items)
            {
                if (canvas.Children.Contains(element))
                    canvas.Children.Remove(element);
            }
        }

        public void Undo()
        {
            foreach (var (element, canvas) in _items)
            {
                if (!canvas.Children.Contains(element))
                    canvas.Children.Add(element);
            }
        }
    }

    public class InkStrokeCommand : ICommand
    {
        private readonly InkCanvas _inkCanvas;
        private readonly StrokeCollection _before;
        private readonly StrokeCollection _after;

        public InkStrokeCommand(InkCanvas inkCanvas, StrokeCollection before, StrokeCollection after)
        {
            _inkCanvas = inkCanvas;
            _before = new StrokeCollection(before);
            _after = new StrokeCollection(after);
        }

        public void Execute()
        {
            _inkCanvas.Strokes.Clear();
            foreach (var s in _after)
                _inkCanvas.Strokes.Add(s);
        }

        public void Undo()
        {
            _inkCanvas.Strokes.Clear();
            foreach (var s in _before)
                _inkCanvas.Strokes.Add(s);
        }
    }

    public class ClearAnnotationsCommand : ICommand
    {
        private sealed class PanelSnapshot
        {
            public required Panel Panel { get; init; }
            public required List<UIElement> Children { get; init; }
        }

        private sealed class InkSnapshot
        {
            public required InkCanvas Canvas { get; init; }
            public required StrokeCollection Strokes { get; init; }
        }

        private readonly List<PanelSnapshot> _shapeSnapshots = new();
        private readonly List<InkSnapshot> _inkSnapshots = new();

        public ClearAnnotationsCommand(IEnumerable<Panel> shapeCanvases, IEnumerable<InkCanvas> inkCanvases)
        {
            foreach (var shapeCanvas in shapeCanvases)
            {
                var children = new List<UIElement>();
                foreach (UIElement child in shapeCanvas.Children)
                    children.Add(child);

                _shapeSnapshots.Add(new PanelSnapshot
                {
                    Panel = shapeCanvas,
                    Children = children
                });
            }

            foreach (var inkCanvas in inkCanvases)
            {
                _inkSnapshots.Add(new InkSnapshot
                {
                    Canvas = inkCanvas,
                    Strokes = new StrokeCollection(inkCanvas.Strokes)
                });
            }
        }

        public void Execute()
        {
            foreach (var shapeSnapshot in _shapeSnapshots)
                shapeSnapshot.Panel.Children.Clear();

            foreach (var inkSnapshot in _inkSnapshots)
                inkSnapshot.Canvas.Strokes.Clear();
        }

        public void Undo()
        {
            foreach (var shapeSnapshot in _shapeSnapshots)
            {
                shapeSnapshot.Panel.Children.Clear();
                foreach (var child in shapeSnapshot.Children)
                    shapeSnapshot.Panel.Children.Add(child);
            }

            foreach (var inkSnapshot in _inkSnapshots)
            {
                inkSnapshot.Canvas.Strokes.Clear();
                foreach (var stroke in inkSnapshot.Strokes)
                    inkSnapshot.Canvas.Strokes.Add(stroke);
            }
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

        public void RecordExternal(ICommand command)
        {
            _undoStack.Push(command);
            _redoStack.Clear();
        }

        public void Undo()
        {
            if (_undoStack.Count == 0)
                return;

            var cmd = _undoStack.Pop();
            cmd.Undo();
            _redoStack.Push(cmd);
        }

        public void Redo()
        {
            if (_redoStack.Count == 0)
                return;

            var cmd = _redoStack.Pop();
            cmd.Execute();
            _undoStack.Push(cmd);
        }

        public void ClearHistory()
        {
            _undoStack.Clear();
            _redoStack.Clear();
        }
    }
}
