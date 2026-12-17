# WinTracker

A small Windows desktop application that measures the time you spend in each program.
Once per second it looks at which application is in front, and adds the elapsed time to it.

- **Home**: the applications used today, with their icon, time and state (running or stopped).
- **Dashboard**: a pie chart of the time per application, for one day or a range of days.
- **Settings**: light or dark theme.

C#, .NET 10, WPF ([WPF UI](https://github.com/lepoco/wpfui), [LiveCharts2](https://github.com/beto-rodriguez/LiveCharts2)), xUnit.

## Run it

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/JeremyCPE/WinTracker
cd WinTracker
dotnet run --project WinTracker -c Release
```

There is no installer. Tracking runs while the window is open, minimised or not, and stops when you close it.

## What is recorded, and where

Everything stays on your computer, in `%APPDATA%\WinTracker`. The application sends nothing over the network.

| File | Content |
| --- | --- |
| `logs\yyyyMMdddatabase.json` | One file per day. For each application: name, path of the executable, process number, category, time spent. |
| `settings\settings.json` | The theme. |

- Window titles, documents, web pages and keystrokes are **not** recorded.
- The files are plain text: anyone with access to your Windows account can read them.
- Files of days more than 30 days old are deleted when the application starts.
- To erase everything, close WinTracker and delete the folder.

## How time is counted

- The time added is the time measured between two checks, not a fixed second per check.
- It goes to the application that was in front at the previous check, so a switch can be off by up to one second.
- A gap of more than 5 seconds means that the computer was asleep. It is not counted.
- At midnight the day is saved and a new count starts.
- The file is written every 10 seconds and when the application closes. A crash loses at most the last 10 seconds or so.
- Programs that Windows does not let WinTracker inspect, such as some programs run as administrator, are not counted.

## Architecture

```mermaid
flowchart LR
    P[ForegroundApplicationProvider<br/>user32.dll] --> T[TrackingService]
    T --> L[Today's list] --> H[Home]
    T --> J[JsonDatabase] --> F[(one JSON file per day)]
    F --> J --> D[Dashboard]
```

| Project | Role |
| --- | --- |
| `WinTracker.Core` | Time counting, storage and models. No Windows dependency, so it can be tested on any OS. |
| `WinTracker` | The WPF application: pages, view models, and the calls to Windows. |
| `WinTracker.Tests` | Unit tests of `WinTracker.Core`, with a simulated clock and temporary folders. |

## Tests

```bash
dotnet test WinTracker.Tests
```

On GitHub, the CI builds the solution on Windows, runs the tests, then starts the real application
([scripts/smoke-test.ps1](scripts/smoke-test.ps1)), checks that it stays alive, and keeps a screenshot and its CPU use.
Do not run that script on your own computer: it erases the recorded data.

## Known limits

- Being in front counts as being used, even when nobody touches the keyboard.
- Applications are told apart by product name. Two programs of the same product share one line.
- Every application is in the category "Others": the model has categories, but no page lets you assign them yet.
- No notification area icon, and no automatic start with Windows.
