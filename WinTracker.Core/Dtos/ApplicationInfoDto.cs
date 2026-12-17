using WinTracker.Models;

namespace WinTracker.Dtos
{
    /// <summary>What is written in the file of the day.</summary>
    public class ApplicationInfoDto(Guid guid, DateOnly dateOnly, ProcessInfo processInfo, string? fileName, CategoryDto categoryDto, TimeSpan timeElapsed)
    {
        public Guid Guid { get; } = guid;
        public DateOnly DateOnly { get; } = dateOnly;
        public ProcessInfo ProcessInfo { get; } = processInfo;
        public string? FileName { get; } = fileName;
        public CategoryDto CategoryDto { get; } = categoryDto;
        public TimeSpan TimeElapsed { get; } = timeElapsed;

        public static List<ApplicationInfo> ToInfoList(IEnumerable<ApplicationInfoDto> dtos)
            => dtos.Select(dto => new ApplicationInfo(
                dto.ProcessInfo, dto.CategoryDto.To(), dto.Guid, dto.DateOnly, dto.TimeElapsed, dto.FileName)).ToList();
    }
}
