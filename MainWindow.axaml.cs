using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using LibVLCSharp.Shared;
using Avalonia.Input;

namespace JenkPlayer;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    public ObservableCollection<Song> Songs { get; } = new();

    private bool _hasSongs;
    private LibVLC _libVlc;
    private MediaPlayer _player;
    private Song? _currentSong;
    private bool _updatingFromTimer;
    private bool _isDraggingSlider;
    
    public bool HasSongs
    {
        get => _hasSongs;
        set
        {
            _hasSongs = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowAddButton));
        }
    }

    public bool ShowAddButton => !HasSongs;

    private double _position;
    private bool _isUpdatingPosition;
  
    private double _volume = 100;

    public double Position
    {
        get => _position;
        set
        {
            if (Math.Abs(_position - value) < 0.1)
                    return;
             
            _position = value;
            OnPropertyChanged(nameof(Position));
            OnPropertyChanged(nameof(CurrentTime));
        }
    }

    public double Duration
    {
        get
        {
            if (_player == null || _player.Length <= 0)
                return 100;

            return (double)_player.Length;
        }   
    }

    public string CurrentTime
    {
        get
        {
            var pos = _position < 0 ? 0 : _position;
            
            var time = TimeSpan.FromMilliseconds(pos);
            return time.ToString(@"mm\:ss");
        }
    }

    public double Volume
    {
        get => _volume;
        set
        {
            if (Math.Abs(_volume - value) < 0.1)
                return;

            _volume = value;
            OnPropertyChanged();

            if (_player != null)
                _player.Volume = (int)value;
        }
    }    
    
    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        
        _libVlc = new LibVLC();
        _player = new MediaPlayer(_libVlc);
        _player.Volume = 100;
        
        PositionSlider.AddHandler(PointerPressedEvent, PositionSlider_Pressed, RoutingStrategies.Tunnel, true);
        PositionSlider.AddHandler(PointerReleasedEvent, PositionSlider_Released, RoutingStrategies.Tunnel, true);

        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(200)
        };

        timer.Tick += (_, _) =>
        {
            if (_player == null || !_player.IsPlaying || _isDraggingSlider) 
                return;

            var currentPos = (double)_player.Time;
            var totalLen = (double)_player.Length;

            if (totalLen > 0)
            {
                 _isUpdatingPosition = true;
                 PositionSlider.Maximum = totalLen;
                 PositionSlider.Value = currentPos;

                 Position = currentPos;
                 
                 _isUpdatingPosition = false;
            }
        };
        timer.Start();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public async void AddFolder_Click(object? sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Wybierz folder z mzuka"
        };

        var folder = await dialog.ShowAsync(this);

        if (folder != null)
        {
            await LoadMusic(folder);
        }
    }

    private async Task LoadMusic(string folderPath)
    {
        var extensions = new[] { ".mp3", ".flac", ".wav", ".ogg", ".m4a"};

        var files = await Task.Run(() =>
             Directory
                .GetFiles(folderPath, "*.*", SearchOption.AllDirectories)
                .Where(f => extensions.Contains(Path.GetExtension(f).ToLower()))
                .ToList()
            );

        foreach (var file in files)
        {
            Songs.Add( new Song
            {
                Title = Path.GetFileNameWithoutExtension(file),
                Path = file
            });
           
        }
        OnPropertyChanged(nameof(Songs));
        HasSongs = Songs.Count > 0;
        Console.WriteLine("Songs count" + Songs.Count);
        Console.WriteLine(HasSongs);
    }

    public void Song_Selected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count == 0)
            return;

        var song = e.AddedItems[0] as Song;

        if (song == null)
            return;

        PlaySong(song);
    }

    private void PlaySong(Song song)
    {
        _currentSong = song;
         
        var media = new Media(_libVlc, song.Path, FromType.FromPath);
        _player.Play(media);

        _isUpdatingPosition = true;
        _position = 0;

        PositionSlider.Value = 0;
        PositionSlider.Minimum = 0;
        
        OnPropertyChanged(nameof(Position));
        OnPropertyChanged(nameof(Duration));
        OnPropertyChanged(nameof(CurrentTime));
        
        _isUpdatingPosition = false;
    }

    private void Play_Click(object? sender, RoutedEventArgs e)
    {
        _player.Play();
    }

    private void Pause_Click(object? sender, RoutedEventArgs e)
    {
        _player.Pause();
    }

    private void Next_Click(object? sender, RoutedEventArgs e)
    {
        if (_currentSong == null)
            return;

        var index = Songs.IndexOf(_currentSong);
        var nextIndex = (index + 1) % Songs.Count;
        
        PlaySong(Songs[nextIndex]);
    }

    private void Prev_Click(object? sender, RoutedEventArgs e)
    {
        if (_currentSong == null)
            return;

        var index = Songs.IndexOf(_currentSong);
        var prevIndex = (index - 1 + Songs.Count) % Songs.Count;
        
        PlaySong(Songs[prevIndex]);
    }

    private void Stop_Click(object? sender, RoutedEventArgs e)
    {
        _player.Stop();
    }

    private void PositionSlider_Pressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        _isDraggingSlider = true;
    }
    
    private async void PositionSlider_Released(object? sender, Avalonia.Input.PointerReleasedEventArgs e)
    {
        if (_player != null)
        {
            long seekTime = (long)PositionSlider.Value;

            _player.Time = seekTime;

            await Task.Delay(200);
        }
        
        _isDraggingSlider = false;
    }
}