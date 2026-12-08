# Auto/Manual và Follow IFC cho Family — 28/11/2026

- Thêm Setup mode Manual/Auto. Auto mặc định shared Family/Type và Level = Follow IFC; có thể chọn một project target chung. Manual giữ lựa chọn trước đó và có Follow IFC cho cả hai field.
- Type matcher chỉ dùng loaded/supported Family types cùng category: tên family/type đầy đủ từ related IFC type được ưu tiên; không thay bằng family khác cùng tên type ngắn. Chỉ dùng type name không đủ family khi có đúng một ứng viên. Trùng/không có match không tự ghép, không strip numeric instance suffix, không tự load/create type.
- Level dùng CurveLevelResolver như Line: tên nguồn duy nhất, cao độ level trong host coordinates, hoặc fallback floor dưới geometry center khi thiếu source level. Không tự tạo level, không chọn ngầm level đầu khi Follow IFC chưa resolve.
- Request lưu SourceTypeIds/SourceLevelIds từng source. Review hiển thị type/level riêng cho mỗi dòng. Backend dùng đúng FamilySymbol/Level từng dòng; adaptive/line-based logic cũng dùng mapped symbol. Preflight kiểm tra category và FamilyPlacementType chung trước khi pick host hoặc chạy transaction. Nếu các nguồn yêu cầu cách đặt khác nhau, cần tách lượt hoặc chọn một type chung.
- Shared fields chỉ dùng trong Auto; Manual type/level không bị ghi đè khi chuyển mode. Create vẫn chỉ ở main Review & Create.

## Kiểm chứng

- Release Revit2023/net48 x64 build: **0 warnings/errors**.
- `UiPreview.exe --test-family-ui <folder>`: **53 checks PASS**, không mở cửa sổ/thao tác model. Gồm 32 checks hồi quy và 21 checks Auto/Manual: qualified matching, ambiguous short names, wrong family/category/unsupported type, type-scoped reference, default Follow IFC, mapping khác type/level cho 2 nguồn, shared override, Manual restoration/Follow IFC, review per-row, missing type/level và mixed placement methods.
- `UiPreview.exe --test-curves`: **91 checks PASS**, không mở cửa sổ.
- Đã render/xem Auto Follow IFC, Manual Follow IFC và Auto unresolved. Ảnh ở `verification/family-auto/`; các dữ liệu/ID mẫu chỉ có trong test, không viết cứng vào code sản phẩm.
- DLL/PDB release copy từ build và đối chiếu SHA-256 trùng khớp. Không thêm .addin/ribbon/installer.
- **Chưa thử đặt Family thật trong Revit.** Lượt này không điều khiển UI Revit, không mở host/point picker, không Create/Transaction/save model. Tests xác minh resolver/UI/request trong bộ nhớ; logic backend mới được build nhưng chưa có kiểm chứng placement runtime.

Hướng dẫn: load release/IFCInfo-Revit2023/IFCInfo_Revit2023.dll qua Add-In Manager → Manual, command IFCInfo.IFCInfoCommand. Mở lại Revit nếu phiên đang giữ DLL cũ. Family Instance → Preview & Create → Auto → Follow IFC → xem từng dòng trong Review trước khi tự xác nhận Create.

---

# Family placement UI — 28/11/2026

## Thay đổi

- Đặt Family dùng cùng cửa sổ chính với Create Line: Source → Elements → Parameters → Preview & Create → Review & Create. Không mở NativePlacementWindow bằng ShowDialog khi chuyển từ Elements/Parameters sang đặt Family.
- Preview có sidebar category cố định, tìm family/type, chính sách xử lý lỗi và hướng dẫn placement. Thẻ bên phải chứa Family/Type, Load Family, Level, Rotation; các trường Top level/System/Length chỉ hiện khi loại placement cần dùng. Dùng chung UiDesign.Field, icon, ô chọn 46 px, màu và khoảng cách như Create Line.
- NativePlacementWindow hỗ trợ DetachBody/SelectConfirmation để dùng cùng main tab flow. Review hiển thị nguồn được check, category, type, reference/top level, rotation và placement. Create chỉ hiện ở Review; Settings không thể submit trực tiếp.
- Back giữ lựa chọn type/level/rotation. Đổi nguồn được check làm mới settings; request chỉ chứa tập nguồn hiện tại. Đóng main window hoặc đổi link/category sẽ đóng editor Family cũ.
- Không mở rộng mapping parameter sang Family: Parameters thông báo giới hạn hiện tại và cho tiếp tục Preview. Backend NativePlacement, cách đặt/host face/control points không thay đổi.

## Kiểm chứng

- Release Revit 2023 / net48 x64: **0 warnings, 0 errors**.
- `UiPreview.exe --test-family-ui <folder>`: **32 checks PASS**, không mở cửa sổ và không chạy thao tác model. Kiểm tra loại/category/level hợp lệ; chặn Create trước Review; rotation NaN/vượt ±360; top level cho family hai level; request giữ type/level/rotation/ID; main tab embedding; Back giữ lựa chọn; đổi nguồn rebuild và submit đúng ID; hồi quy catalog family và load-family availability.
- `UiPreview.exe --test-curves`: **91 checks PASS**, không mở cửa sổ. Đây là hồi quy Line/Service/Slope sau khi tích hợp main tabs.
- Đã render và xem `verification/family-ui/family-preview-embedded.png`, `family-review-embedded.png`: cùng main tabs, không popup dark header; field Family/Type, Level, Rotation trong card; bảng Review và nút Create đúng bước.
- DLL/PDB release được copy từ output build và so khớp SHA-256. Không copy Autodesk API DLL vào release.
- **Chưa chạy command tương tác/đặt Family thật trong Revit ở lượt này.** Không dùng MCP để tạo phần tử, không sửa/lưu model, không điều khiển chuột/bàn phím. Test UI dùng dữ liệu giả và chỉ tạo ReplacementRequest trong bộ nhớ.

## Chạy thử

Load `release/IFCInfo-Revit2023/IFCInfo_Revit2023.dll` qua Add-In Manager → Manual, command `IFCInfo.IFCInfoCommand`. Nếu Revit giữ DLL cũ, mở lại Revit trước khi load.

Chọn Family Instance và category → check nguồn → Parameters (thông báo chưa hỗ trợ mapping Family) → Preview & Create → chọn type/level/rotation → Review & Create. Chỉ người dùng xác nhận Create mới đi tiếp tới backend đặt family/host/points như trước.
