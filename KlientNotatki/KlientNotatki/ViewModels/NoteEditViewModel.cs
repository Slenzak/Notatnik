using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using KlientNotatki.Models;
using KlientNotatki.Services;

namespace KlientNotatki.ViewModels
{
    internal class NoteEditViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        void OnPropertyChanged([CallerMemberName] string? p = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));

        private string _title;
        public string Title
        {
            get => _title;
            set { _title = value; OnPropertyChanged(); }
        }

        private string _text;
        public string Text
        {
            get => _text;
            set 
            { 
                _text = value; 
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsEncrypted));
            }
        }

        private string _encryptionPassword;
        public string EncryptionPassword
        {
            get => _encryptionPassword;
            set 
            { 
                _encryptionPassword = value; 
                OnPropertyChanged();
            }
        }

        public bool IsEncrypted => _note.encrypted && Text == "[Encrypted - Enter password to decrypt]";

        public ICommand DecryptCommand { get; }

        private async void DecryptNote()
        {
            if (string.IsNullOrWhiteSpace(EncryptionPassword))
            {
                await App.Current.MainPage.DisplayAlert("Error", "Please enter a password to decrypt.", "OK");
                return;
            }

            if (_note.encrypted)
            {
                string decrypted = Encryption.Decrypt(_note.text ?? "", EncryptionPassword);
                if (decrypted != _note.text && decrypted != "[Encrypted - Enter password to decrypt]")
                {
                    Text = decrypted;
                    PasswordStorage.StorePassword(_note.filename ?? "", EncryptionPassword);
                    OnPropertyChanged(nameof(IsEncrypted));
                }
                else
                {
                    await App.Current.MainPage.DisplayAlert("Error", "Wrong password. Cannot decrypt note.", "OK");
                }
            }
        }

        public ObservableCollection<TagItem> AvailableTags { get; set; } = new();

        public ICommand SaveCommand { get; }
        public ICommand CancelCommand { get; }

        private readonly NetworkClient _client;
        private readonly NoteModel _note;
        private readonly bool _isNewNote;
        private readonly string _originalFilename;

        public NoteEditViewModel(NetworkClient client, NoteModel? existingNote = null)
        {
            _client = client;
            
            if (existingNote != null)
            {
                _note = existingNote;
                _isNewNote = false;
                _originalFilename = existingNote.filename ?? "";
                Title = existingNote.filename ?? "";
                
                if (existingNote.encrypted)
                {
                    string? storedPassword = PasswordStorage.GetPassword(existingNote.filename ?? "");
                    if (!string.IsNullOrWhiteSpace(storedPassword))
                    {
                        EncryptionPassword = storedPassword;
                        string decrypted = Encryption.Decrypt(existingNote.text ?? "", storedPassword);
                        if (decrypted != existingNote.text && decrypted != "[Encrypted - Enter password to decrypt]")
                        {
                            Text = decrypted;
                            OnPropertyChanged(nameof(IsEncrypted));
                        }
                        else
                        {
                            Text = "[Encrypted - Enter password to decrypt]";
                            EncryptionPassword = "";
                        }
                    }
                    else
                    {
                        Text = "[Encrypted - Enter password to decrypt]";
                    }
                }
                else
                {
                    Text = existingNote.text ?? "";
                }
            }
            else
            {
                _note = new NoteModel
                {
                    filename = "note-" + DateTime.Now.Ticks,
                    text = "",
                    created = DateTime.Now.ToString(),
                    encrypted = false,
                    tags = new string[0],
                    version = 1
                };
                _isNewNote = true;
                _originalFilename = "";
                Title = "";
                Text = "";
            }

            InitializeTags();

            SaveCommand = new Command(SaveNote);
            CancelCommand = new Command(Cancel);
            DecryptCommand = new Command(DecryptNote);
        }

        private void InitializeTags()
        {
            var commonTags = new[] { "work", "personal", "important", "todo", "idea", "reminder", "project", "meeting" };
            foreach (var tag in commonTags)
            {
                bool isSelected = _note.tags?.Contains(tag) ?? false;
                AvailableTags.Add(new TagItem { Name = tag, IsSelected = isSelected });
            }
        }

        public void ToggleTag(TagItem tag)
        {
            if (tag != null)
            {
                tag.IsSelected = !tag.IsSelected;
            }
        }

        private async void SaveNote()
        {
            if (string.IsNullOrWhiteSpace(Title))
            {
                await App.Current.MainPage.DisplayAlert("Error", "Please enter a title.", "OK");
                return;
            }

            _note.filename = Title;
            _note.tags = AvailableTags.Where(t => t.IsSelected).Select(t => t.Name).ToArray();

            if (_note.encrypted && Text == "[Encrypted - Enter password to decrypt]")
            {
                if (string.IsNullOrWhiteSpace(EncryptionPassword))
                {
                    await App.Current.MainPage.DisplayAlert("Warning", "Note remains encrypted. Enter password to decrypt before editing.", "OK");
                    return;
                }
                else
                {
                    await App.Current.MainPage.DisplayAlert("Error", "Please enter the password to decrypt the note first.", "OK");
                    return;
                }
            }
            if (!string.IsNullOrWhiteSpace(EncryptionPassword))
            {
                _note.text = Encryption.Encrypt(Text, EncryptionPassword);
                _note.encrypted = true;
                PasswordStorage.StorePassword(_note.filename, EncryptionPassword);
            }
            else
            {
                _note.text = Text;
                _note.encrypted = false;
                PasswordStorage.ClearPassword(_note.filename);
            }
            
            if (_isNewNote)
            {
                _note.created = DateTime.Now.ToString();
                _note.version = 1;
                _client.CreateNote(_note);
            }
            else
            {
                if (!string.IsNullOrEmpty(_originalFilename) && _originalFilename != Title)
                {
                    _note.version++;
                    var oldNote = new NoteModel { filename = _originalFilename };
                    _client.DeleteNote(oldNote);
                    _client.CreateNote(_note);
                }
                else
                {
                    _note.version++;
                    _client.UpdateNote(_note);
                }
            }

            _client.RequestNotes();
            Cancel();
        }

        private async void Cancel()
        {
            await Shell.Current.GoToAsync("..");
        }
    }

    internal class TagItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        void OnPropertyChanged([CallerMemberName] string? p = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));

        private string _name;
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); OnPropertyChanged(nameof(BackgroundColor)); }
        }

        public string BackgroundColor => IsSelected ? "#ADD8E6" : "#D3D3D3";
    }
}

