# Funka (中国菜) — Point of Sale

**Funka** is an offline-first mobile Point of Sale (POS) application built with **.NET MAUI** and **SQLite (Async)** for counter-service **Chinese cuisine** eateries. Designed strictly for cashiers in Philippine Peso (**PHP / `₱`**), it streamlines order taking, dish customization, **QRPh** & **Cash** checkout, digital **E-Receipts**, and daily sales tracking without requiring an active internet connection.

---

## Features

- **Cashier Authentication:** Pre-provisioned `Employee ID` + `Password` sign-in (no self-signup) with a Data Privacy Act of 2012 (RA 10173) compliance notice.
- **Chinese Cuisine Menu POS:** Searchable 2-column catalog organized across **All**, **Mains**, **Dumplings**, **Desserts**, and **Beverages**.
- **Dish-Specific Customization Sliders:** Expandable option rows tailored per dish (Portion Size, Spicy Level, Cooking Style, Sugar Level, Extras/Add-ons) plus single-digit quantity controls.
- **QRPh & Cash Checkout:**
  - **QRPh:** Displays a centered static merchant QR pop-up (`Generate Now`) with optional transaction reference `#` entry and cashier confirmation.
  - **Cash:** Inline cash-received input, quick-tender chips (`Exact`, `₱600`, `₱1,000`), and live change calculation.
- **PH 12% VAT-Inclusive E-Receipts:** Generates itemized digital receipts with a verification QR code (`FNKYYYYMMDDXXXX`) and share support.
- **Order History & Today Sales:** Search by receipt number, filter by `All` / `QRPh` / `Cash`, inspect a 2-item summary (`+# more`), and view live daily sales totals.
- **Cashier-Only Settings:** Toggle default order type (`Dine-In` / `Takeout`), order chime sound, auto-open E-Receipt, preview the store QRPh code, check local SQLite status, and export today's shift summary.

---

## Tech Stack

- **Framework:** .NET MAUI (C# / XAML, MVVM)
- **Local Database:** SQLite Async via [`sqlite-net-pcl`](https://github.com/praeclarum/sqlite-net) (`SQLiteAsyncConnection`, WAL mode, atomic checkout transactions)
- **Design System:** Neutral Light Mode (`#F5F5F5` / `#FAFAFA`, Soft Coral `#D95B50`, Soft Jade `#3E8E63`, zero pure black `#000` or pure white `#FFF`, zero gradients), Poppins + Noto Sans SC typography, Lucide outline icons

---

## Installation

> Funka is installed directly by cloning this repository and building it locally with the **.NET MAUI** toolchain.
>
> ### Prerequisites

Before cloning, ensure your machine has:

- **Git** installed
- **.NET SDK 8.0** (or **.NET 9.0**) — [Download .NET](https://dotnet.microsoft.com/download)
- **.NET MAUI Workload**
- **IDE (recommended):**
  - **Windows:** [Visual Studio 2022](https://visualstudio.microsoft.com/) (v17.8+) with the **.NET Multi-platform App UI development** workload enabled
  - **macOS / Windows (CLI or VS Code):** Visual Studio Code with the **C# Dev Kit** & **.NET MAUI** extensions
- **Target Device / Emulator:** Android Emulator (API 29+) or a physical Android device with USB Debugging enabled *(macOS required for iOS builds)*

### 1. Clone the Repository

```bash

git clone https://github.com/<your-username>/funka-pos.git


cd funka-pos

```

### 2. Install the .NET MAUI Workload

If you haven't installed the MAUI workload via Visual Studio Installer or CLI yet:

```bash

dotnet workload install maui

```

*(Optional)* Verify your environment is ready:

```bash

dotnet workload list

```

### 3. Restore NuGet Packages

```bash

dotnet restore

```

### 4. Build and Run

#### Option A — Using Visual Studio 2022 (Recommended)

1. Open `FunkaPos.sln` in Visual Studio 2022.
2. Select your target framework and emulator/device in the toolbar (e.g., **Android Emulator**).
3. Press **F5** (or click **Run**) to build and deploy the app.

#### Option B — Using the .NET CLI

Run on **Android** (with an emulator running or device connected):

```bash

dotnet build -t:Run -f net8.0-android

```

Run on **Windows**:

```bash

dotnet build -t:Run -f net8.0-windows10.0.19041.0

```

Run on **iOS Simulator** *(macOS only)*:

```bash

dotnet build -t:Run -f net8.0-ios

```

*(Replace `net8.0-*` with `net9.0-*` if your project targets .NET 9.)*

---

## Usage

1. **Sign In:** Launch the app and sign in using a pre-provisioned cashier **Employee ID** (e.g., `EMP-0104`) and **Password**.
2. **Build an Order:** Browse **Home** or filter by category (**Mains**, **Dumplings**, **Desserts**, **Beverages**). Tap any dish to open its customization slider, select options & quantity, and tap **Add to Order**.
3. **Confirm Order:** Tap the floating Soft Coral **Active Order Bar** at the bottom of **Home**, choose **Dine-In** or **Takeout**, and select **QRPh** or **Cash**:
   - **QRPh:** Tap **Generate Now** to display the QRPh pop-up for the customer to scan, optionally enter the reference `#`, and tap **Confirm Payment Received**.
   - **Cash:** Enter or tap a quick-cash amount (`Exact`, `₱600`, `₱1,000`), verify **Change Due**, and tap **Confirm Cash Payment**.
4. **Issue E-Receipt:** On **Payment Successful**, tap **View E-Receipt** to display or share the digital receipt, or tap **New Order** to return to **Home**.
5. **Review Orders & Settings:** Use the bottom navigation bar to check **Order History** (search by receipt `#`, filter by `QRPh`/`Cash`, view `Today Sales`) or adjust cashier preferences in **Settings**.

--- 

## Database Overview (SQLite Async)

The app initializes a local database (`funka_pos.db3`) inside `FileSystem.AppDataDirectory` on first launch with WAL journaling enabled and automatic menu seeding:

| Table | Purpose |
| --- | --- |
| `Employees` | Pre-provisioned cashier accounts (`EmployeeCode`, salted `PasswordHash`, `IsActive`, `LastLoginAt`) |
| `Categories` | Menu categories (`Mains`, `Dumplings`, `Desserts`, `Beverages`) |
| `MenuItems` | Dishes, base prices (`₱`), subtitles, image keys, and `AllergensJson` |
| `MenuOptionGroups` | Dish-specific single-select & multi-select customization groups |
| `MenuOptionChoices` | Individual option choices with price deltas and default flags |
| `ActiveCartItems` | Persisted draft cart so in-progress orders survive app restarts |
| `Orders` | Completed transactions (`#FNK-XXXX`, `ReceiptCode`, `EmployeeId`, `OrderType`, `PaymentMethod`, PH 12% VAT breakdown) |
| `OrderItems` | Immutable line-item snapshots for accurate E-Receipts and historical records |
| `PosSettings` | Singleton cashier preferences (`DefaultOrderType`, sound, auto-receipt, QRPh path, atomic sequence counter) |

## Support

If you run into build issues or bugs while running the project locally, please open an issue in the repository's **Issues** tab with your .NET SDK version (`dotnet --info`) and target platform.

---

## Contributing

Contributions and pull requests are welcome. For major changes, please open an issue first to discuss what you would like to change:

1. Fork the repository.
2. Create a feature branch (`git checkout -b feature/your-feature`).
3. Commit your changes (`git commit -m "Add your feature"`).
4. Push to the branch (`git push origin feature/your-feature`).
5. Open a Pull Request.

---

## Authors and Acknowledgment

- **Author:** `<Your Name / Team Name>`
- **Acknowledgments:**
  - [.NET MAUI](https://dotnet.microsoft.com/apps/maui) & [`sqlite-net-pcl`](https://github.com/praeclarum/sqlite-net)
  - [Lucide Icons](https://lucide.dev/)
  - [Poppins](https://fonts.google.com/specimen/Poppins) & [Noto Sans SC](https://fonts.google.com/specimen/Noto+Sans+SC)
  - README structure adapted from [Make a README](https://www.makeareadme.com/)

---

## License

This project is licensed under the [MIT License](https://choosealicense.com/licenses/mit/).
