# Funka — MAUI build spec (from the Figma file)

Food-ordering cashier app ("Funka 中国菜"), portrait phone, light mode only. Retain the design **exactly**.

## Sources of truth (all in `design/`)
- `screens/*.png` — every Figma frame at **2x** (divide pixel coords by 2 for MAUI units). Frame = 411×823.
  Home, Home - Mains/Dumplings/Desserts/Beverages, Home - Active Order, 8× "<Dish> - Slider" (412×740 sheet),
  Confirm Order - QRPh, Confirm Order - Cash, QRPh Payment - Popup (356×605), Payment Successful - Popup (340×389), E-Receipt.
- `funka_spec.json` — exact layout tree for every frame: `{n:name,t:type,x,y,w,h,layout,gap,pad[t,r,b,l],align,size,r:radius,fill,stroke,fx:effects,text,font:"Poppins <Style> size/lineHeight",c:children}`.
  Query it with node instead of reading it whole, e.g.
  `node -e "const s=require('./funka_spec.json');console.log(JSON.stringify(s['E-Receipt'],null,1))" | head -200`
- `system/DS/*.png` — design system sheets (colors, type, icons, components, option rows, pattern).

## Already built (do not rewrite; extend only if needed and say so)
- `app/Resources/Styles/Colors.xaml` tokens (BgCanvas #F5F5F5, BgSurface #FAFAFA, BgSubtle #ECECEC, BorderDefault #DFDFDF,
  BorderHairline #E7E7E7, InkPrimary #1F1F1F, InkSecondary #595959, InkMuted #8C8C8C, OnBrand #FAFAFA, Coral #D95B50,
  CoralPressed #C44B41, CoralSoft #F7E8E6, CoralBorder #E8B8B3, Success #3E8E63, Warning #C68432 …, Backdrop #000@25%).
- `app/Resources/Styles/Styles.xaml` — Label text styles (Display, Heading1, Heading2, Title, Price, Body, BodyMedium,
  ButtonText, Caption, Badge) and Shadows `Elevation` (cards: 0,3 r12 #1F1F1F@6%) and `Glass` (0,4 r16 @5%).
  Fonts aliases: PoppinsRegular / PoppinsMedium / PoppinsSemiBold / PoppinsBold.
- Icons are plain images: `app/Resources/Images/ic_<name>_<color>.svg`, used as `Source="ic_plus_coral.png"` in `Image`/`ImageButton`.
  Names: arrowright banknote check chevron(down) chevron_wrap chevronleft cup extras(circle-plus) filter flame menu minus plus
  portion(layers) qrcode receipt search settings style(sparkle) sugar(droplet) temp(thermometer) trash utensils x.
  Colors: ink #1F1F1F, ink2 #595959, muted #8C8C8C, coral #D95B50, light #FAFAFA, success #3E8E63.
  Set WidthRequest/HeightRequest from the spec. OptionGroup.Icon is Pascal case ("Utensils") → lower-case it for the file name.
- `app/Models/Menu.cs`, `MenuData.cs` — all 8 dishes, prices, allergens, option groups, choices, defaults, accent rules.
- `app/Services/OrderService.cs` — the current order at `App.Order` (Lines: List<CartLine>, Number, OrderId "#FNK-0001",
  ReceiptCode, ItemCount, Total, Vat 12% inclusive, Type DineIn/Takeout, Payment QRPh/Cash, Reference, PaidAt, LastSavedOrderId,
  Add, Remove, Clear(nextNumber)). No change event: after changing it, refresh labels and reassign `ItemsSource` yourself.
- `app/Services/OrderRepository.cs` — SQLite at `App.OrderRepo` (lab StudentRepository pattern): `await GetNextOrderNumber()`,
  `await SaveOrder(App.Order)` → row id (0 = failed: show `App.OrderRepo.StatusMessage` with DisplayAlertAsync),
  `await GetOrder(id)`, `await GetOrderLines(id)`. Models: `app/Models/OrderRecord.cs` (OrderRecord, OrderLineRecord).
- `CartLine.DescriptorText` = "Solo • Mild • +Beef, Noodles"; `Dish.PriceText` = "₱380".
- `app/Motion.cs` — exact prototype timings/easings (use these constants).
- Images (`app/Resources/Images`): food_hot_pot, food_dumplings, food_char_siu, food_peking_duck, food_xiao_long_bao,
  food_tang_yuan, food_milk_tea, food_soft_drinks (.png, transparent 1024px originals), pattern_lowpoly.png (1024 tile,
  #1F1F1F base), logo_funka.png (88×50 "Funka 中国菜"), brand_qrph.png (QRPh logo).
  Category circles reuse food images: All=food_dumplings, Mains=food_hot_pot, Dumplings=food_xiao_long_bao,
  Desserts=food_tang_yuan, Beverages=food_milk_tea.
- Shell: route "home" = HomePage; "confirm" = ConfirmOrderPage; "receipt" = ReceiptPage. Nav bar hidden.
  Navigate with `Shell.Current.GoToAsync("confirm", false)` (all page changes are instant in the prototype).

## Prototype connections (exact)
| From | Trigger | Action | Transition |
|---|---|---|---|
| Category chip | tap | switch filter (Home ↔ Home - <Cat>) | instant |
| Product card | tap | open dish Slider overlay, bottom-center, backdrop #000@25%, tap outside closes | MOVE_IN from bottom 500ms EASE_IN |
| Slider Grabber | drag | close overlay | — |
| Option row header | tap | expand/collapse (chips appear, chevron flips, rows below push down) | SMART_ANIMATE 280ms ease-in-out |
| Choice chip | tap | select (coral fill), row summary updates, row collapses | SMART_ANIMATE 240ms ease-in-out |
| Quantity +/− | tap | count change | SMART_ANIMATE 160ms ease-in-out |
| Add to Order | tap | close sheet → Home with Active Order bar | SMART_ANIMATE 250ms EASE_OUT |
| Active Order bar | tap | Confirm Order (QRPh selected) | instant |
| Confirm Order back | tap | Home (Active Order) | instant |
| Payment option Cash/QRPh | tap | switch method (Confirm Order - Cash / QRPh) | instant |
| "Generate QR" (QRPh) | tap | QRPh Payment popup, centered, backdrop 25%, outside tap ignored | DISSOLVE 200ms ease-in-out |
| QRPh popup close (X) | tap | close popup | — |
| "Confirm Payment Received" | tap | swap popup → Payment Successful | DISSOLVE 200ms ease-in-out |
| "Confirm Cash Payment" (Cash) | tap | Payment Successful popup | DISSOLVE 200ms ease-in-out |
| Success "View E-Receipt" | tap | E-Receipt | instant |
| Success / Receipt "New Order", Receipt back | tap | Home (cart cleared: `App.Order.Clear(await App.OrderRepo.GetNextOrderNumber())`, then `GoToAsync("//home", false)`) | instant |

Real-app behavior beyond the prototype (keep the look identical): totals are computed live
(Add to Order = (base + option surcharges) × qty; cart bar = sum), item count is real, trash removes a line,
Dine-In/Takeout toggle works, search filters by name, quantity min 1 (− button looks disabled #595959 fill at 1;
max 5 shows + disabled, per DS "Quantity" sheet).

## Rules
### Code style: ONLY what the user's course labs use (school project; it must read like their code)
- XAML `ContentPage` + code-behind. Name elements with `x:Name`; wire events as XAML attributes (`Clicked="OnAddClicked"`,
  `TextChanged=...`, page `NavigatedTo="OnNavigatedTo"` to refresh when a page is shown).
  Handlers: `private void` / `private async void On...(object sender, EventArgs e)`.
- Layouts: ScrollView, VerticalStackLayout, HorizontalStackLayout, Grid (Row/ColumnDefinitions), Border (`StrokeShape="RoundRectangle 16"`).
- Controls: Label, Button, ImageButton, Image, Entry, Editor, BoxView, CollectionView with `DataTemplate` + `{Binding Prop}`;
  ItemsSource set in code-behind. Two-column grid allowed: `ItemsLayout="VerticalGrid, 2"`.
- **Taps = Button / ImageButton only. No GestureRecognizers.** For a tappable card/row, lay a transparent `Button`
  (BackgroundColor="Transparent", BorderWidth="0") over it in the same Grid cell. Inside a CollectionView template pass the item with
  `CommandParameter="{Binding .}"` and read `((Button)sender).CommandParameter` in the Clicked handler.
- Show/hide with `IsVisible`; change colors/text/sources from code-behind (like the labs' ImageButton source swap).
- Alerts: `await DisplayAlertAsync(title, message, "OK")`; validation via try/catch + `throw new Exception(...)`.
- Animations ONLY via `TranslateTo`, `FadeTo`, `ScaleTo`, `RotateTo` (awaited) with the Motion.cs constants.
- Navigation: `await Shell.Current.GoToAsync("confirm", false)` etc.
- NOT allowed: MVVM/ViewModels, INotifyPropertyChanged, BindableProperty, custom controls/ContentViews, DI, ObservableCollection,
  records, converters, triggers/VisualStateManager, GestureRecognizers, Shapes/Path, CommunityToolkit or other new packages, ICommand.
- Plain C#: classes with `{ get; set; }`, if/else, foreach, simple LINQ, string interpolation. Short comments on non-obvious parts.
- The design will keep changing: use the existing styles/tokens instead of inline hex so a design update touches one place.

### Design
- Poppins only; no #FFFFFF / #000000; no gradients; use tokens, not new hex values (pattern/shadow colors excepted).
- Measure from `funka_spec.json` (sizes, padding, gaps, radii, font size/weight) — do not eyeball.
- Price format: "₱" + integer part in the price style + ".00" smaller muted (see cards/hero); totals elsewhere "₱590.00".
- Own only your files. Do not edit files owned by another agent or the shared foundation (if you truly need a shared
  change, make the minimal additive change and report it).
- Build check (separate output dir so parallel builds don't collide):
  `dotnet build app/Funka.csproj -f net10.0-windows10.0.19041.0 -v q -nologo -p:IntermediateOutputPath=obj/<you>/ -p:OutputPath=bin/<you>/`
  Fix all errors you introduce. Do not run the app.
