using System.ComponentModel;
using WinTracker.Dtos;

namespace WinTracker.Models
{
    /// <summary>The time spent on one application during one day.</summary>
    public class ApplicationInfo : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private TimeSpan _timeElapsed;
        private State _state;

        public Guid Guid { get; }

        public DateOnly DateOnly { get; }

        /// <summary>Path of the executable, used to show its icon.</summary>
        public string? FileName { get; }

        public ProcessInfo ProcessInfo { get; }

        public Category Category { get; }

        public State State
        {
            get => _state;
            private set
            {
                if (_state == value) return;
                _state = value;
                OnPropertyChanged(nameof(State));
            }
        }

        public TimeSpan TimeElapsed
        {
            get => _timeElapsed;
            private set
            {
                _timeElapsed = value;
                OnPropertyChanged(nameof(TimeElapsed));
            }
        }

        /// <summary>An application seen for the first time during <paramref name="day"/>.</summary>
        public ApplicationInfo(ProcessInfo processInfo, string? fileName, DateOnly day)
            : this(processInfo, new Category(), Guid.NewGuid(), day, TimeSpan.Zero, fileName)
        {
        }

        public ApplicationInfo(ProcessInfo processInfo, Category category, Guid guid, DateOnly dateOnly, TimeSpan timeElapsed, string? fileName)
        {
            Guid = guid;
            DateOnly = dateOnly;
            ProcessInfo = processInfo;
            Category = category;
            _timeElapsed = timeElapsed;
            _state = State.Stopped;
            FileName = fileName;
        }

        public void Start() => State = State.Running;

        public void Stop() => State = State.Stopped;

        public void AddTime(TimeSpan time) => TimeElapsed += time;

        /// <summary>
        /// Same application, even if its path changed: many programs install each version in a new folder.
        /// </summary>
        public bool Match(ApplicationInfo other) => Match(other.ProcessInfo);

        public bool Match(ProcessInfo process) => ProcessInfo.ProcessName == process.ProcessName;

        public static List<ApplicationInfoDto> ToDtoList(IEnumerable<ApplicationInfo> applicationInfos)
            => applicationInfos.Select(ToDto).ToList();

        public static ApplicationInfoDto ToDto(ApplicationInfo info)
            => new(info.Guid, info.DateOnly, info.ProcessInfo, info.FileName, CategoryDto.From(info.Category), info.TimeElapsed);

        private void OnPropertyChanged(string propertyName)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
