# Kho Phim Manager v2.0 — mã nguồn

## V2.0 — phạm vi ba yêu cầu đã chốt

- Cửa sổ chi tiết: poster bên trái; tên dịch lớn phía trên tên Trung, mỗi tên có biểu tượng sao chép; thông số, thể loại, mô tả, thủ vai và các phần bên phải. Chỉ hiển thị thông tin thực sự có trong dữ liệu, không tạo số lượt xem hoặc nút tải giả.
- Tất cả thẻ phim và danh sách trong ba tab nội bộ hiển thị tên dịch đã lưu. Khi bản dịch có sẵn, ứng dụng đổi tên thư mục thật, giữ số thứ tự và chuẩn hóa phần thành S1, S2… nếu nhận diện được. Bật tự động dịch và cấu hình API trong Cài đặt để dịch các phim chưa có bản dịch; việc này có thể phát sinh phí API. Khi chưa có bản dịch thì dùng tên thư mục hiện có. F5 thử lại khi lỗi dịch/đổi tên.
- Chuột phải trên poster → Xếp hàng hoặc Bỏ xếp hàng. Xếp hàng giữ số cũ của bất kỳ phần liên quan; nếu không có thì lấy số lớn nhất trong kho + 1. Các phần sử dụng chung tên và số. Xem danh sách đổi tên trước khi xác nhận. Bỏ xếp hàng khôi phục tên dịch của mỗi phần (hoặc tên thủ công / tên trước khi xếp hàng nếu chưa dịch). Không thay số của phim khác. Nếu số cũ xung đột hoặc thư mục đích đã tồn tại, thao tác dừng.
- Nút ✎ ngay cạnh tên dưới poster (hoặc ở danh sách): sửa tên cơ sở của phim hiện tại, giữ số thứ tự và phần; Enter lưu, Esc hoặc rời ô nhập hủy. Tên thủ công được lưu trong cài đặt và không bị dịch tự động ghi đè. Xếp hàng lại để đồng bộ tên chung cho các phần.
- Nhận diện phần dựa trên title gốc, hậu tố phần, ID liên quan từ dữ liệu trang đã lưu, và hậu tố số nhỏ trong tên thư mục cũ. Không thể đảm bảo nhận đúng mọi phim thiếu dữ liệu; hãy kiểm tra bản xem trước. Tên không hợp lệ trên Windows được làm sạch, không ghi đè đích trùng. Thư mục được đổi bằng Directory.Move, không xóa video hay sửa Series.json.
- Không thực hiện yêu cầu 04 và 05 cũ: không thêm cửa sổ tải/gộp, không tích hợp/sửa tab kho Hồng Quả. Nguồn v1.1.1 chỉ có ba tab kho nội bộ; các chức năng của V1.2.2 Preview không nằm trong mã nguồn này.

**An toàn:** Sao lưu kho phim và `%LOCALAPPDATA%\KhoPhimManager` trước khi chạy, nên thử với bản sao nhỏ trước vì V2.0 có thể tự đổi tên thư mục khi có bản dịch. Không chạy đồng thời nhiều phiên bản hoặc đổi tên khi phần mềm khác đang xử lý phim. Không có cơ chế đảm bảo khóa được mọi tác vụ của ứng dụng bên ngoài.

**Trạng thái:** Mã nguồn đã chỉnh sửa; chưa chạy được .NET/WPF, chưa tạo EXE hoặc xác nhận API thật. GitHub Actions được cấu hình chạy test rồi mới build portable win-x64. Các mục bên dưới mô tả hướng dẫn và chức năng được kế thừa từ V1.1.1.

Ứng dụng quản lý kho phim offline trên Windows 10 (22H2) / Windows 11 x64, viết bằng C# + WPF (.NET 10). Không tích hợp downloader số 14, không yêu cầu Python; quản lý kho offline, chỉ gọi mạng khi bật hoặc chủ động dùng chức năng lấy thông tin/dịch. Mỗi thư mục con trực tiếp của kho là một phim; chương trình chỉ đọc thư mục và dữ liệu gốc.

## Đóng gói trên GitHub (không cần cài phần mềm lập trình)

1. Giải nén ZIP mã nguồn. Tạo repo mới tại https://github.com/new, tên `KhoPhimManager` (Public hoặc Private). Có thể tích Add a README file để có nhánh main.
2. Mở repo → Code (Mã) → Add file (Thêm tệp) → Upload files (Tải tệp lên). Kéo **nội dung bên trong** thư mục mã nguồn (thư mục `KhoPhimManager`, `Tests`, tệp `README.md`) vào, không kéo cả thư mục bọc ngoài. Commit changes (Cam kết thay đổi). Gitignore là tùy chọn.
3. Nếu `.github` bị báo ẩn, bỏ qua khi tải. Trên repo chọn Add file → Create new file (Tạo tệp mới). Nhập tên `.github/workflows/build.yml`. Mở tệp `build.yml` trong `.github/workflows` ở máy bằng Notepad (hoặc dùng bản workflow tải riêng), sao chép toàn bộ rồi dán vào GitHub. Commit changes. Cần đặt đúng ở thư mục gốc repo, không đặt trong `KhoPhimManager/`.
4. Vào tab Actions (Hành động) → Build Kho Phim Manager Windows. Workflow tự chạy khi push lên main/master. Hoặc bấm Run workflow → chọn main → Run workflow. Nếu repo mới bị tắt Actions, bật trong Settings → Actions → General theo quyền repo.
5. Mở lượt chạy. Bước test phải thành công trước khi build. Khi toàn bộ lượt chạy xanh, kéo xuống Artifacts (Tệp tạo tác) → `KhoPhimManager-v2.0-Windows-x64`.
6. Giải nén ZIP tải về. GitHub có thể bọc thêm một ZIP bên ngoài: giải nén tiếp `KhoPhimManager-v2.0-win-x64.zip`. Chạy `KhoPhimManager.exe` trong thư mục đã giải nén. **Không tách riêng EXE khỏi các DLL cùng thư mục.** Không cần cài .NET hay Python vì gói tự chứa runtime. Đây là bản portable, không phải Setup.exe. Bản chưa ký số; kiểm tra nguồn và không tắt bảo mật Windows.

Nếu build lỗi, mở bước màu đỏ, sao chép phần log lỗi đầu tiên (có tên tệp và số dòng) để sửa chính xác. Không tự thay phiên bản SDK hoặc thư viện hàng loạt.

## Nâng cấp từ bản v1.0/v1.1 đang chạy ổn

1. Thoát phiên bản đang mở. Mở Win+R, nhập `%LOCALAPPDATA%\KhoPhimManager`, sao lưu toàn bộ thư mục này ra nơi khác (đặc biệt settings.json và settings.json.bak). Không xóa dữ liệu kho phim.
2. Trong repo `Quanlykhophim` hiện tại, tải đè toàn bộ nội dung thư mục `KhoPhimManager`, `Tests`, `README.md`, `KIEM-TRA.txt` từ ZIP v2.0, đúng cấp thư mục. Các file C# mới và thư mục `Assets` phải có đầy đủ. Giữ nguyên `.gitignore` cũ hoặc bỏ qua nếu không có.
3. Mở `.github/workflows/build.yml` đang có trên repo, nhấn Edit, dán nội dung file workflow v2.0 trong ZIP (hoặc bản tải riêng), commit. Nếu workflow chưa tồn tại thì tạo theo bước 3 ở trên.
4. Chạy Actions trên commit mới nhất (không Re-run jobs của commit v1.0). Khi thành công tải artifact v2.0; giải nén vào thư mục MỚI, không ghi đè bản đang chạy. Chạy v2.0. Ứng dụng dùng cùng LocalAppData và cùng định danh phim như v1.0. Không chạy hai bản đồng thời. Nếu muốn quay về bản cũ, đóng v2.0 rồi phục hồi bản sao lưu cài đặt nếu cần.

## Tính năng v1.1.1 (yêu cầu 1–13)

- Cài đặt → Tùy chỉnh giao diện, biểu tượng và dịch thuật. Tab Giao diện: màu #RRGGBB, chiều rộng thanh bên, bo góc, khoảng cách ảnh, cỡ chữ, số dòng, độ tối hover, hiển thị số video/dung lượng/trạng thái phát hành, màu Tooltip và nút khôi phục mặc định. Áp dụng rồi Lưu cài đặt ở cửa sổ chính; không cần build lại khi đổi các thông số này. Một số màu phụ và icon chức năng giữ cố định để dễ nhận diện.
- Tab Biểu tượng: chọn ICO/PNG/JPG, xem trước, chuyển thành ICO và lưu vào LocalAppData. Có lựa chọn tạo/cập nhật shortcut Desktop; cửa sổ đổi icon sau khi lưu. Taskbar ghim có thể cần bỏ ghim rồi ghim lại. Icon gốc nhúng trong EXE phải build lại khi đổi; muốn thay icon nhúng thì thay `KhoPhimManager/Assets/app.ico` trước khi build.
- Tooltip có nền/chữ tương phản và tự xuống dòng. Nhấn vào poster hoặc tên phim để xem hộp thoại chi tiết; nhấn nút thao tác riêng trên poster không mở hộp thoại.
- Link Hongguo chỉ được tạo từ ID số hợp lệ (giữ ID dưới dạng chuỗi); trái mở trình duyệt, phải sao chép. Không tải video.
- Hộp thoại: poster trái, tên folder, tên Trung, bản dịch tên và mô tả, nguồn mô tả, thông tin số tập/video, thể loại, danh sách phần nếu có dữ liệu rõ ràng. Có nút mở thư mục, mở/sao chép link, sao chép tên/mô tả. Dùng `intro` từ JSON nếu trang không đọc được. Bấm Cập nhật từ Hongguo để lấy mô tả. Trình đọc HTML chỉ hỗ trợ nhãn mô tả `简介` hoặc metadata JSON-LD rõ ràng; nếu HTML động, đổi cấu trúc, HTTP redirect hoặc bị chặn, dùng dữ liệu cũ.
- Số phần: không suy ra từ số tập. Chỉ đọc danh sách mùa `containsSeason` được khai báo rõ ràng trong JSON-LD nếu có. Ngoài ra, hiển thị các thư mục trong kho có tên gốc trùng phần tên cơ sở và hậu tố phần/mùa rõ ràng (ví dụ 第六季, Phần 6); đây là đối chiếu tên, không khẳng định toàn bộ mùa trên Hongguo. Nếu không có dữ liệu trực tuyến rõ ràng, báo chưa xác định tổng số phần. Chưa hỗ trợ xác định phần sắp phát hành một cách đáng tin cậy. Có link khi biết đúng ID; phần có trong kho mở chi tiết và hiện trạng thái thực hiện.
- Tab Dịch thuật: mặc định tắt mạng/tự dịch. Chọn Gemini, OpenAI hoặc API tùy chỉnh tương thích OpenAI, nhập API Key và tên model phù hợp tài khoản (model mặc định là gợi ý có thể đổi). API Key mã hóa bằng DPAPI Windows cho người dùng hiện tại, không lưu plaintext trong settings hoặc gửi lên GitHub. Tự động dịch khi mở phim hoặc nhấn Dịch / dịch lại. Chỉ gửi tên gốc và mô tả, không gửi file video hay đường dẫn. Dịch có thể tính phí. Bản dịch được cache theo cặp tên/mô tả; mô tả online cũng được cache để xem offline. Không tự động dịch hàng loạt khi quét kho. Cần Internet cho truy cập Hongguo/dịch mới, không cần Internet để duyệt kho và xem bản dịch đã lưu. Chưa tích hợp mô hình offline hay Google Cloud Translation.

## Điều chỉnh v1.1.1

- ComboBox, danh sách thả xuống và ô mật khẩu dùng màu theme thay vì nền trắng. Thanh cuộn mảnh 6 DIP mặc định, điều chỉnh 3–12 DIP trong giao diện, không có nút mũi tên.
- Nhấn ô màu cạnh mã HEX để chọn từ bảng màu hoặc phối RGB bằng thanh trượt, xem mẫu giao diện trực tiếp. Nhấn Áp dụng rồi Lưu cài đặt.
- Ba trạng thái độc lập: chưa thực hiện, đã thực hiện, không thực hiện. Dữ liệu Done cũ được giữ; Skipped là tập hợp mới, không di chuyển phim. Ở chế độ toàn màn hình, nút chuyển tab luân phiên cả ba mục.
- Kéo zoom về thấp nhất (75 DIP) để xem danh sách với poster 40×60, các biểu tượng thao tác nằm ngang và Tooltip. Tăng zoom về 90 trở lên để trở lại dạng lưới.
- API tùy chỉnh: chọn OpenAI Compatible, nhập Base URL HTTPS chính xác do nhà cung cấp cấp (ví dụ nếu được xác nhận: https://ai.starimg.ru/v1), nhập API Key đã kích hoạt và model. Nút lấy danh sách gọi GET /models; kiểm tra kết nối thử dịch một chuỗi ngắn qua POST /chat/completions (có thể tốn token). Nếu máy chủ không hỗ trợ danh sách model, nhập tên thủ công. Không đảm bảo dịch vụ bên thứ ba tương thích; chưa thử API thật. Key của custom được mã hóa DPAPI theo từng Base URL; thay URL sẽ xóa ô key để tránh gửi nhầm. Không dùng mã kích hoạt thay key thực tế nếu nhà cung cấp yêu cầu kích hoạt trước. Không chia sẻ key hoặc tải lên GitHub.
- Không tải phim (yêu cầu 14).

## Sử dụng

- Cài đặt → Chọn thư mục kho phim → Lưu cài đặt. Ví dụ `E:\2. Kho phim AI`.
- Mỗi folder con trực tiếp là 1 phim. Đọc `poster.jpg` và `Series.json` không phân biệt chữ hoa/thường. Các video trong folder và thư mục con sâu hơn được tính số lượng + dung lượng; bỏ qua junction/symlink để tránh vòng lặp. Không mở URL cover trong JSON. Nếu thiếu poster/JSON hoặc JSON lỗi, vẫn hiển thị tên folder và dữ liệu đọc được.
- Tên hiển thị là tên folder thực tế; tên gốc trong JSON có thể xem khi bấm tên phim. Bấm ảnh bìa hoặc tên phim để mở chi tiết, xem tên Trung và bản dịch nếu có. `episodeCount` là tổng tập phát hành; số video trong folder là số tệp thực tế, không suy đoán số tập trong video đã ghép.
- Rê chuột lên poster: nút Folder mở đúng thư mục phim, biểu tượng Link mở Hongguo (chuột phải sao chép), ✓ đánh dấu đã thực hiện, biểu tượng đồng hồ đánh dấu chưa thực hiện. Nút cấm đánh dấu không thực hiện, có thể chuyển lại. Phim chuyển tab ngay, không di chuyển file. Phim mới mặc định chưa thực hiện. Badge Đang ra/Hoàn thành lấy từ `complete`, độc lập với trạng thái tự đánh dấu.
- Thanh trượt 75–270 DIP (75 là dạng danh sách), +/- hoặc Ctrl + cuộn chuột trên danh sách để đổi cỡ poster; ảnh tỷ lệ 2:3, lưới tự đổi số cột. F11/ESC toàn màn hình, nút ☰ ẩn/hiện sidebar. Khi sidebar ẩn, dùng nút chuyển tab phía trên. F5 quét lại; Ctrl+F tìm theo tên.
- Cài đặt cho phép sắp xếp theo tên (thứ tự số tự nhiên như Explorer), ngày sửa đổi, ngày tạo, dung lượng video. Tùy chọn theo Explorer đọc cột sắp xếp đầu tiên của cửa sổ Explorer đang mở đúng đường dẫn, khoảng 3 giây/lần. Hỗ trợ tên/ngày sửa đổi/ngày tạo; nếu không đọc được, dùng lựa chọn thủ công. Không đồng bộ group-by, thứ tự kéo tay, nhiều cột hoặc mọi kiểu view đặc biệt; Windows 11 tab Explorer/ổ mạng có thể không trả dữ liệu COM. Dung lượng video không nhất thiết giống cột Size của Explorer.
- Tự đồng bộ: FileSystemWatcher theo dõi folder/file (chờ 650ms sau sự kiện để gom thay đổi), quét nền và quét dự phòng mỗi 30 giây khi bật tự đồng bộ. Chỉ làm mới lưới nếu dữ liệu thay đổi. File lớn đang được tải có thể cần thêm thời gian; khi ngắt ổ đĩa, kho có thể trống tạm thời, trạng thái đã đánh dấu vẫn giữ.
- Trạng thái và cấu hình lưu ở `%LOCALAPPDATA%\KhoPhimManager\settings.json`, có bản `.bak`. Không sửa `Series.json` hay file video. Sao lưu tệp này nếu cần chuyển máy. Windows filesystem ID + volume + creation time giúp giữ trạng thái qua đổi tên trên NTFS. Nếu không có ID, dùng ID phim, cuối cùng dùng đường dẫn (rename khi app đang theo dõi được hỗ trợ). Với ổ mạng, thư mục trùng ID, đổi ổ hoặc chuyển/copy sang máy khác, trạng thái có thể không được giữ hoặc có thể trùng; cần kiểm tra lại. Không tự xóa lịch sử trạng thái khi phim biến mất.
- Poster chỉ giải mã khi hàng được hiển thị, giới hạn 4 tác vụ ảnh cùng lúc. Dung lượng được tính từ video, không bao gồm poster/JSON/SRT.

## Kiểm thử / phát triển

Workflow GitHub chạy bộ test console không cần package bên ngoài, rồi biên dịch XAML và C# trước khi publish. Test bao gồm Unicode, ID chuỗi, số tập/video, dung lượng, sắp xếp, rename, lưu trạng thái, JSON lỗi, khôi phục backup. Thêm test link, giới hạn giao diện, tương thích settings v1.0, parse mô tả, danh sách mùa rõ ràng và khóa cache (tổng 29 kiểm thử). Chạy thủ công nếu đã có SDK .NET 10:

```powershell
dotnet run --project Tests/Tests.csproj -c Release
dotnet build KhoPhimManager/KhoPhimManager.csproj -c Release
dotnet publish KhoPhimManager/KhoPhimManager.csproj -c Release -r win-x64 --self-contained true -o publish
```

Mã nguồn được tạo trong môi trường Linux không có SDK .NET hoặc Windows GUI, nên **chưa chạy test C# hay build Windows thực tế tại đây**. Workflow sẽ xác nhận compile và test khi chạy. Sau khi có EXE, cần thử mở ứng dụng, chọn kho, đổi tên folder và poster từ Explorer, đánh dấu phim, khởi động lại, kiểm tra F11/zoom và sắp xếp Explorer trên máy thực tế. Không có cam kết về tốc độ cụ thể hoặc dung lượng ZIP thực tế cho đến khi build/test.
