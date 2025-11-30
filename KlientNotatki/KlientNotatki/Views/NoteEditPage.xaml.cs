using KlientNotatki.ViewModels;

namespace KlientNotatki
{
    public partial class NoteEditPage : ContentPage
    {
        public NoteEditPage()
        {
            InitializeComponent();
        }

        private void OnTagClicked(object sender, EventArgs e)
        {
            if (sender is Button button && button.BindingContext is TagItem tag)
            {
                if (BindingContext is NoteEditViewModel viewModel)
                {
                    viewModel.ToggleTag(tag);
                }
            }
        }
    }
}

