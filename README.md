# SmallSteps

SmallSteps is a local desktop application designed to help people document personal progress over time.

Built with .NET 10.0, Avalonia 12.0.3, and SQLite, it provides a flexible tracking system for custom activities, journals, workouts, or personal goals.

## Project Overview

SmallSteps is a cross-platform desktop application that allows users to create custom trackers for various activities. Each tracker can have multiple fields (checkboxes, durations, or text inputs) to capture specific details about each entry. The application stores all data locally using SQLite database, ensuring privacy and offline functionality.

Key features include:
- Create and manage custom trackers with personalized field configurations
- Track progress over time with entries that contain responses to tracker fields
- Archive and restore trackers for organization
- Desktop application built with Avalonia UI framework
- Console application for command-line usage

## Architecture & Solution Structure

The project follows a clean architecture pattern with the following projects:

### Domain Layer (`SmallSteps.Domain`)
Contains core business logic and domain models:
- `Tracker`: Represents a tracking category with name, icon, description, and archived status
- `FieldDefinition`: Defines the types of data that can be captured (Checkbox, Duration, Text)
- `Entry`: Represents a time-stamped observation or session belonging to a tracker
- `Response`: Captures values for specific fields in an entry

### Application Layer (`SmallSteps.Application`)
Contains use cases and application logic:
- Tracker management use cases: Create, Get All, Rename, Archive, Restore
- Entry management use cases: Add, Get History, Update, Delete
- Defines abstractions for repositories through interfaces in `Abstractions` namespace

### Infrastructure Layer (`SmallSteps.Infrastructure`)
Provides data persistence and infrastructure services:
- SQLite database implementation with schema management
- Repositories for trackers and entries using SQLite
- Database connection factory
- Schema migration support

### Desktop Application (`SmallSteps.Desktop`)
Avalonia-based desktop application with:
- Modern UI built with Avalonia 12.0.3
- MVVM pattern implementation
- Navigation between different views (home, trackers, tracker detail, settings)
- Theme and palette support

### Console Application (`SmallSteps.Console`)
Command-line interface for basic operations:
- Text-based menu system
- Direct access to core functionality
- Simple way to interact with the application without GUI

### Tests (`SmallSteps.Tests`)
Comprehensive test coverage across all layers:
- Domain tests for business logic validation
- Application tests for use case behavior
- Infrastructure tests for database operations
- Desktop UI tests for Avalonia components
- Console tests for command-line functionality

## Tech Stack & Dependencies

### Core Frameworks
- .NET 10.0 (Target framework)
- Avalonia UI 12.0.3 (Cross-platform UI framework)
- SQLite via Microsoft.Data.Sqlite 11.0.1

### Development Tools
- CommunityToolkit.Mvvm 8.4.1 (MVVM helpers)
- xUnit 2.9.3 (Testing framework)
- Coverlet 6.0.4 (Code coverage)

### UI Components
- Avalonia.Desktop 12.0.3
- Avalonia.Themes.Fluent 12.0.3
- Avalonia.Fonts.Inter 12.0.3

## Prerequisites & Setup

### Required Software
- .NET 10.0 SDK (or later)
- Git (for cloning the repository)

### Build Instructions

1. Clone the repository:
   ```bash
   git clone https://github.com/blyssmew/SmallSteps.git
   cd SmallSteps
   ```

2. Restore dependencies:
   ```bash
   dotnet restore
   ```

3. Build the solution:
   ```bash
   dotnet build
   ```

### Running the Applications

#### Desktop Application
```bash
dotnet run --project SmallSteps.Desktop
```

#### Console Application
```bash
dotnet run --project SmallSteps.Console
```

## Data & Persistence

### Database Storage
- All data is stored locally in a SQLite database file
- Database location: `%LocalApplicationData%\SmallSteps\smallsteps.db` (typically `C:\Users\<Username>\AppData\Local\SmallSteps\smallsteps.db`)
- This path ensures data persistence across application sessions

### Schema Management
The application includes schema versioning and migration support:
- Current schema version: 2
- Automatic initialization of database on first run
- Migration from version 1 to 2 (added Icon and Description columns to Trackers)

### Database Structure
The SQLite database contains four main tables:
- `Trackers`: Stores tracker information including name, icon, description, and archived status
- `FieldDefinitions`: Defines the fields for each tracker with type and display order
- `Entries`: Records time-stamped observations belonging to trackers
- `Responses`: Captures field values for each entry

## Testing & Coverage

### Test Run Commands
```bash
# Run all tests
dotnet test

# Run tests with coverage
dotnet test --collect:"XPlat Code Coverage" --results-directory:TestResults

# Run specific test project
dotnet test SmallSteps.Tests

# Run tests for specific layer
dotnet test SmallSteps.Tests --filter "FullyQualifiedName~Domain"
```

### Test Categories
- Domain tests validate business logic and data integrity
- Application tests verify use case behavior 
- Infrastructure tests ensure database operations work correctly
- Desktop tests cover Avalonia UI components
- Console tests verify command-line functionality

## License

This project is licensed under the GNU General Public License v3.0 - see the [COPYING](COPYING) file for details.
