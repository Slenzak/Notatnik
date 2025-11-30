using KlientNotatki.Models;
using KlientNotatki.ViewModels;

namespace KlientNotatki
{
    public partial class MainPage : ContentPage
    {
        public MainPage()
        {
            InitializeComponent();
        }

        private void OnViewNoteClicked(object sender, EventArgs e)
        {
            var note = GetNoteFromButton(sender);
            if (note != null && BindingContext is MainViewModel viewModel)
            {
                viewModel.ViewNote(note);
            }
        }

        private void OnUpdateNoteClicked(object sender, EventArgs e)
        {
            var note = GetNoteFromButton(sender);
            if (note != null && BindingContext is MainViewModel viewModel)
            {
                viewModel.UpdateNote(note);
            }
        }

        private void OnDeleteNoteClicked(object sender, EventArgs e)
        {
            var note = GetNoteFromButton(sender);
            if (note != null && BindingContext is MainViewModel viewModel)
            {
                viewModel.DeleteNote(note);
            }
        }

        private NoteModel? GetNoteFromButton(object sender)
        {
            if (sender is Button button)
            {
                var parent = button.Parent;
                while (parent != null)
                {
                    if (parent is Frame frame && frame.BindingContext is NoteModel note)
                    {
                        return note;
                    }
                    parent = parent.Parent;
                }
            }
            return null;
        }

        private void OnFilterTagClicked(object sender, EventArgs e)
        {
            if (sender is Button button && button.Text != null && BindingContext is MainViewModel viewModel)
            {
                viewModel.ToggleFilterTag(button.Text);
                UpdateFilterButtonAppearance(button, viewModel.IsTagSelected(button.Text));
            }
        }

        private void OnClearFilterClicked(object sender, EventArgs e)
        {
            if (BindingContext is MainViewModel viewModel)
            {
                viewModel.ClearFilter();
                UpdateAllFilterButtons(viewModel);
            }
        }

        private void UpdateFilterButtonAppearance(Button button, bool isSelected)
        {
            button.BackgroundColor = isSelected ? Color.FromArgb("#ADD8E6") : Color.FromArgb("#D3D3D3");
        }

        private void UpdateAllFilterButtons(MainViewModel viewModel)
        {
            if (Content is VerticalStackLayout mainLayout)
            {
                foreach (var child in mainLayout.Children)
                {
                    if (child is StackLayout stackLayout)
                    {
                        UpdateFilterButtonsInLayout(stackLayout, viewModel);
                    }
                }
            }
        }

        private void UpdateFilterButtonsInLayout(Layout layout, MainViewModel viewModel)
        {
            foreach (var child in layout.Children)
            {
                if (child is Button button && button.Text != "Clear All" && !string.IsNullOrEmpty(button.Text))
                {
                    UpdateFilterButtonAppearance(button, viewModel.IsTagSelected(button.Text));
                }
                else if (child is Layout childLayout)
                {
                    UpdateFilterButtonsInLayout(childLayout, viewModel);
                }
            }
        }
    }
}
