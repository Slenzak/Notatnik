using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;
using System.Threading.Tasks;
using System.Windows.Input;
using KlientNotatki.Models;
using KlientNotatki.Services;
using Microsoft.Maui.Storage;

namespace KlientNotatki.ViewModels
{
    internal class MainViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        void OnPropertyChanged([CallerMemberName]string? p=null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));


        private ObservableCollection<NoteModel> _notes = new();
        public ObservableCollection<NoteModel> Notes 
        { 
            get => _notes;
            set 
            { 
                if (_notes != null)
                {
                    _notes.CollectionChanged -= Notes_CollectionChanged;
                }
                _notes = value ?? new ObservableCollection<NoteModel>();
                _notes.CollectionChanged += Notes_CollectionChanged;
                OnPropertyChanged();
                UpdateCollectionViewProperties();
                ApplyFilter();
            }
        }

        private ObservableCollection<NoteModel> _filteredNotes = new();
        public ObservableCollection<NoteModel> FilteredNotes
        {
            get => _filteredNotes;
            set
            {
                _filteredNotes = value;
                OnPropertyChanged();
                UpdateCollectionViewProperties();
            }
        }

        private ObservableCollection<string> _selectedFilterTags = new();
        public ObservableCollection<string> SelectedFilterTags
        {
            get => _selectedFilterTags;
            set
            {
                _selectedFilterTags = value;
                OnPropertyChanged();
                ApplyFilter();
            }
        }

        public ObservableCollection<string> AvailableTags { get; set; } = new();

        public bool IsTagSelected(string tag)
        {
            return SelectedFilterTags.Contains(tag);
        }

        public void ToggleFilterTag(string tag)
        {
            if (SelectedFilterTags.Contains(tag))
            {
                SelectedFilterTags.Remove(tag);
            }
            else
            {
                SelectedFilterTags.Add(tag);
            }
            OnPropertyChanged(nameof(SelectedFilterTags));
            // Notify that tag selection changed for UI updates
            OnPropertyChanged($"IsTagSelected_{tag}");
            ApplyFilter();
        }

        public void ClearFilter()
        {
            var tagsToNotify = SelectedFilterTags.ToList();
            SelectedFilterTags.Clear();
            OnPropertyChanged(nameof(SelectedFilterTags));
            // Notify all previously selected tags
            foreach (var tag in tagsToNotify)
            {
                OnPropertyChanged($"IsTagSelected_{tag}");
            }
            ApplyFilter();
        }

        private void Notes_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            UpdateCollectionViewProperties();
            UpdateAvailableTags();
            ApplyFilter();
        }

        private void UpdateCollectionViewProperties()
        {
            OnPropertyChanged(nameof(CollectionViewHeight));
            OnPropertyChanged(nameof(HasNotes));
        }

        public bool HasNotes => FilteredNotes.Count > 0;

        public double CollectionViewHeight
        {
            get
            {
                if (FilteredNotes == null || FilteredNotes.Count == 0) return 0;
                
                int visibleNotes = Math.Min(FilteredNotes.Count, 5);
                double calculatedHeight = visibleNotes * 100;
                
                return Math.Max(Math.Min(calculatedHeight, 350), 100);
            }
        }

        private void ApplyFilter()
        {
            FilteredNotes.Clear();
            
            if (SelectedFilterTags.Count == 0)
            {
                // No filter - show all notes
                foreach (var note in Notes)
                {
                    FilteredNotes.Add(note);
                }
            }
            else
            {
                // Filter by selected tags (OR logic - note has any of the selected tags)
                foreach (var note in Notes)
                {
                    if (note.tags != null)
                    {
                        bool hasAnySelectedTag = SelectedFilterTags.Any(selectedTag => note.tags.Contains(selectedTag));
                        if (hasAnySelectedTag)
                        {
                            FilteredNotes.Add(note);
                        }
                    }
                }
            }
            
            UpdateCollectionViewProperties();
        }

        private void UpdateAvailableTags()
        {
            var allTags = new HashSet<string>();
            foreach (var note in Notes)
            {
                if (note.tags != null)
                {
                    foreach (var tag in note.tags)
                    {
                        allTags.Add(tag);
                    }
                }
            }

            AvailableTags.Clear();
            foreach (var tag in allTags.OrderBy(t => t))
            {
                AvailableTags.Add(tag);
            }
        }


        private string _userName;
        public string UserName
        {
            get => _userName;
            set { _userName = value; OnPropertyChanged(nameof(UserName)); }
        }

        private string _password;
        public string Password
        {
            get => _password;
            set { _password = value; OnPropertyChanged(nameof(Password)); }
        }

        private string _serverIP = "127.0.0.1";
        public string ServerIP
        {
            get => _serverIP;
            set { _serverIP = value; OnPropertyChanged(nameof(ServerIP)); }
        }

        private string _serverPort = "12345";
        public string ServerPort
        {
            get => _serverPort;
            set { _serverPort = value; OnPropertyChanged(nameof(ServerPort)); }
        }
        private bool _isLoggedIn;
        public bool IsLoggedIn
        {
            get => _isLoggedIn;
            set
            {
                if (_isLoggedIn != value)
                {
                    _isLoggedIn = value;
                    OnPropertyChanged(nameof(IsLoggedIn));
                    OnPropertyChanged(nameof(IsLoggedOut));
                }
            }
        }

        public bool IsLoggedOut => !IsLoggedIn;

        private readonly NetworkClient _client = new();


        public ICommand ConnectCommand { get; }
        public ICommand DisconnectCommand { get; }
        public ICommand LoadNotesCommand { get; }
        public ICommand AddNoteCommand { get; }
        public ICommand ViewNoteCommand { get; }
        public ICommand UpdateNoteCommand { get; }
        public ICommand DeleteNoteCommand { get; }
        public ICommand FilterByTagCommand { get; }
        public ICommand ClearFilterCommand { get; }
        public ICommand GenerateDocumentationCommand { get; }


        public MainViewModel()
        {
            _notes.CollectionChanged += Notes_CollectionChanged;
            ConnectCommand = new Command(async () => await Connect());
            DisconnectCommand = new Command(async () => await Disconnect());
            LoadNotesCommand = new Command(() => _client.RequestNotes());
            AddNoteCommand = new Command(AddNote);
            ViewNoteCommand = new Command<NoteModel>(ViewNote);
            UpdateNoteCommand = new Command<NoteModel>(UpdateNote);
            DeleteNoteCommand = new Command<NoteModel>(DeleteNote);
            FilterByTagCommand = new Command<string>(tag => ToggleFilterTag(tag));
            ClearFilterCommand = new Command(() => ClearFilter());
            GenerateDocumentationCommand = new Command(async () => await GenerateDocumentation());


            _client.NotesReceived += json =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    HandleNotes(json);
                });
            };
            _client.ServerMessage += msg =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    App.Current.MainPage.DisplayAlert("Login", msg+" to server", "OK");
                });
            };

            _client.ErrorMessage += err =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    App.Current.MainPage.DisplayAlert("Error", err, "OK");
                });
            };
        }


        private async Task Connect()
        {
            if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Password))
            {
                await App.Current.MainPage.DisplayAlert("Error", "Please enter both username and password.", "OK");
                return;
            }

            if (await _client.ConnectAsync(ServerIP, ServerPort, UserName, Password))
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    IsLoggedIn = true;
                });
            }
            else
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    IsLoggedIn = false;
                });
            }
        }

        private async Task Disconnect()
        {
            _client.Disconnect(UserName);
            // Clear stored passwords for security
            PasswordStorage.ClearAll();
            MainThread.BeginInvokeOnMainThread(() =>
            {
                IsLoggedIn = false;
                Notes.Clear();
            });
            await App.Current.MainPage.DisplayAlert("Logout", "You have been disconected from the server.", "OK");
        }


        private void HandleNotes(string json)
        {
            try
            {
                var list = JsonSerializer.Deserialize<List<NoteModel>>(json);
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    Notes.Clear();
                    if (list != null)
                    {
                        foreach (var n in list) Notes.Add(n);
                    }
                    UpdateAvailableTags();
                    ApplyFilter();
                });
            }
            catch (Exception ex)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    App.Current.MainPage.DisplayAlert("Error", $"Failed to load notes: {ex.Message}", "OK");
                });
            }
        }


        private async void AddNote()
        {
            if (!_client.IsConnected)
            {
                await App.Current.MainPage.DisplayAlert("Error", "Not connected to server.", "OK");
                return;
            }

            var viewModel = new NoteEditViewModel(_client);
            var page = new NoteEditPage
            {
                BindingContext = viewModel
            };
            await Shell.Current.Navigation.PushAsync(page);
        }

        public async void ViewNote(NoteModel note)
        {
            if (note == null) return;

            string content = note.text ?? "No content";
            
            if (note.encrypted)
            {
                string? storedPassword = PasswordStorage.GetPassword(note.filename ?? "");
                string password = storedPassword ?? "";
                if (string.IsNullOrWhiteSpace(password))
                {
                    password = await App.Current.MainPage.DisplayPromptAsync(
                        "Encrypted Note", 
                        "This note is encrypted. Enter password to decrypt:",
                        "OK",
                        "Cancel",
                        "",
                        -1,
                        Keyboard.Default,
                        "") ?? "";
                }

                if (!string.IsNullOrWhiteSpace(password))
                {
                    content = Encryption.Decrypt(note.text ?? "", password);
                    if (content == note.text)
                    {
                        content = "[Decryption failed - wrong password]";
                    }
                    else
                    {
                        PasswordStorage.StorePassword(note.filename ?? "", password);
                    }
                }
                else
                {
                    content = "[Encrypted - password required]";
                }
            }

            string tagsText = note.tags != null && note.tags.Length > 0 
                ? string.Join(", ", note.tags) 
                : "No tags";

            string message = $"Title: {note.filename}\n\n" +
                           $"Content: {content}\n\n" +
                           $"Created: {note.created}\n" +
                           $"Tags: {tagsText}\n" +
                           $"Version: {note.version}\n" +
                           $"Encrypted: {(note.encrypted ? "Yes" : "No")}";

            await App.Current.MainPage.DisplayAlert("Note Details", message, "OK");
        }

        public async void UpdateNote(NoteModel note)
        {
            if (note == null) return;

            if (!_client.IsConnected)
            {
                await App.Current.MainPage.DisplayAlert("Error", "Not connected to server.", "OK");
                return;
            }

            var viewModel = new NoteEditViewModel(_client, note);
            var page = new NoteEditPage
            {
                BindingContext = viewModel
            };
            await Shell.Current.Navigation.PushAsync(page);
        }

        public async void DeleteNote(NoteModel note)
        {
            if (note == null) return;

            if (!_client.IsConnected)
            {
                await App.Current.MainPage.DisplayAlert("Error", "Not connected to server.", "OK");
                return;
            }

            bool confirm = await App.Current.MainPage.DisplayAlert(
                "Delete Note", 
                $"Are you sure you want to delete '{note.filename}'?", 
                "Yes", 
                "No");

            if (confirm)
            {
                _client.DeleteNote(note);
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    Notes.Remove(note);
                });
                _client.RequestNotes();
            }
        }

        private async Task GenerateDocumentation()
        {
            try
            {
                // Get the project root directory using assembly location
                string? assemblyPath = Assembly.GetExecutingAssembly().Location;
                string projectPath = assemblyPath ?? AppDomain.CurrentDomain.BaseDirectory;
                
                // Navigate up to the project root (from bin/Debug/net8.0-...)
                if (!string.IsNullOrEmpty(assemblyPath))
                {
                    projectPath = Path.GetDirectoryName(assemblyPath) ?? projectPath;
                }
                
                // Go up directories until we find Services or ViewModels folder
                while (!Directory.Exists(Path.Combine(projectPath, "Services")) && 
                       !Directory.Exists(Path.Combine(projectPath, "ViewModels")) &&
                       projectPath != Path.GetPathRoot(projectPath))
                {
                    var parent = Path.GetDirectoryName(projectPath);
                    if (string.IsNullOrEmpty(parent) || parent == projectPath)
                        break;
                    projectPath = parent;
                }

                // If we still can't find the project structure, try current directory
                if (!Directory.Exists(Path.Combine(projectPath, "Services")) && 
                    !Directory.Exists(Path.Combine(projectPath, "ViewModels")))
                {
                    var currentDir = Directory.GetCurrentDirectory();
                    if (Directory.Exists(Path.Combine(currentDir, "Services")) || 
                        Directory.Exists(Path.Combine(currentDir, "ViewModels")))
                    {
                        projectPath = currentDir;
                    }
                }

                string html = DocumentationGenerator.GenerateDocumentation(projectPath);

                // Save to a file
                string fileName = $"Documentation_{DateTime.Now:yyyyMMdd_HHmmss}.html";
                string filePath = Path.Combine(FileSystem.CacheDirectory, fileName);

                await File.WriteAllTextAsync(filePath, html);

                await App.Current.MainPage.DisplayAlert(
                    "Documentation Generated", 
                    $"Documentation has been generated successfully!\n\nFile saved to:\n{filePath}\n\nYou can find it in the app's cache directory.", 
                    "OK");
            }
            catch (Exception ex)
            {
                await App.Current.MainPage.DisplayAlert("Error", $"Failed to generate documentation: {ex.Message}", "OK");
            }
        }
        
    }
}
