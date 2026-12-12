# Bản chỉnh sửa V1.2.2-preview – Tải video và gộp an toàn

- Chọn Kho phim Hồng Quả ở thanh bên: thay nội dung chính, không mở hộp thoại kho phim. Nút Về kho nội bộ hoặc các tab bên trái để quay lại.
- Ô URL có thể nhập https://hongguoduanju.com/ hoặc đường dẫn danh mục/xếp hạng chính thức (HTTPS, chỉ tên miền hongguoduanju.com và www). Nhấn Kết nối. URL được lưu.
- Lưới phim: bố cục ảnh bìa bo góc, số tập trên bìa, tên phim dưới bìa; click bìa để mở chi tiết. Danh mục chính và bộ lọc đọc từ liên kết HTML công khai; nếu trang không có dữ liệu, báo lỗi và thử dùng cache. Không giả lập số tập, số mùa, điểm đánh giá.
- Trang web gốc: nhúng website thực trong vùng nội dung chính bằng WebView2, giúp duyệt đúng các mục trên website thay vì phụ thuộc bộ phân tích HTML. Nếu máy chưa có WebView2 Runtime thì cần cài Microsoft Edge WebView2 Runtime (Evergreen). Chế độ web không tự lấy link tải phim và không tự dịch nội dung website.
- Tùy chỉnh giao diện: thay cỡ ảnh, khoảng cách và bật/tắt tên phim, số tập, phần; lưu cấu hình. Chỉ tác động lưới Hồng Quả.
- Giữ giao diện kho phim và quản lý nội bộ của V1.2.1. Thêm bộ đọc link tải công khai/manifest; chưa xác minh Hồng Quả công bố các link tải này.
- Chưa biên dịch/kiểm thử WPF trên Windows tại môi trường tạo mã nguồn. Đã kiểm tra XML/XAML đọc được và thêm kiểm thử dữ liệu mẫu và kiểm thử gộp có điều kiện. GitHub Actions sẽ chạy test trước khi đóng gói.
- Tên artifact: KhoPhimManager-v1.2.2-preview-Windows-x64. Không ghi đè kho dữ liệu thật trước khi thử nghiệm.

---

# Kho Phim Manager V1.2.2-preview

**Bản mã nguồn thử nghiệm, không phải bản V1.2 đã hoàn tất hoặc đã được biên dịch.** Phát triển trên mã nguồn V1.1.1 (C#, WPF, .NET 10). Không bao gồm bộ máy, giấy phép hay file DLL của Hongguo Downloader mẫu. Các chức năng cũ được giữ trong mã nguồn nhưng chưa kiểm thử hồi quy trên Windows.

## Đóng gói trên GitHub (không cần cài Python hoặc .NET trên máy)

1. Giải nén ZIP. Tạo repository mới để thử nghiệm, ví dụ `Quanlykhophim-v12-preview`, hoặc tạo nhánh riêng và giữ bản V1.1.1.
2. Upload **nội dung** của ZIP vào thư mục gốc repo: `KhoPhimManager`, `Tests`, `README.md`, `README-v1.1.1.md`, `HUONG-DAN-TAI-V1.2.2.md`, `KIEM-TRA.txt`, `.gitignore` và `.github/workflows/build.yml`. Không đưa cả thư mục bao ngoài vào repo.
3. Nếu giao diện upload bỏ qua `.github`, dùng Add file → Create new file và nhập chính xác `.github/workflows/build.yml`, sao chép toàn bộ nội dung workflow từ ZIP rồi Commit. Workflow không dùng API Key cá nhân.
4. Vào Actions → Build Kho Phim Manager Windows → Run workflow → chọn nhánh mới → Run workflow. Nếu chạy theo push main/master, mở lượt chạy mới nhất.
5. Chỉ tải artifact `KhoPhimManager-v1.2.2-preview-Windows-x64` khi các bước test và publish đều xanh. Giải nén ZIP tải về (có thể có hai lớp ZIP), chạy `KhoPhimManager.exe` cùng toàn bộ DLL. Không tách riêng EXE. Nếu build đỏ, gửi nội dung lỗi đầu tiên ở Actions.
6. Không ghi đè bản V1.1.1 đang chạy. Tắt bản cũ, sao lưu `%LOCALAPPDATA%\KhoPhimManager` và **thử trên bản sao nhỏ của kho phim** trước, do chức năng đổi tên/xóa tệp có tác động thực tế. Cấu hình và bản dịch cũ dùng cùng thư mục LocalAppData. Không chạy song song hai phiên bản.

## Chức năng mới và phạm vi thực tế

- 01: Cửa sổ Khám phá Hồng Quả, đọc HTML công khai của các trang danh mục theo trang, gồm hoạt hình, người đóng và AI, lọc thử huyền huyễn, ảnh bìa/tên/số tập nếu nhận dạng được; lưu cache từng trang. **Chưa xác nhận parser trên HTML trực tiếp từ ứng dụng, chưa có toàn bộ kho phim, bộ lọc đầy đủ hay xác nhận số phần.** Ký hiệu S? là chưa xác định phần. Không giả định số phần từ số tập.
- 02: Cửa sổ chi tiết thử nghiệm, ưu tiên tên dịch rồi tên gốc; lấy mô tả và phần qua trình đọc dữ liệu công khai kế thừa V1.1.1. Nút Xem mở trang gốc. Chưa có dữ liệu điểm hot/lượt xem, chất lượng/size từng tập và giao diện đầy đủ như mẫu.
- 03: Dịch tự động cho kho nội bộ khi ứng dụng quét phim, và tên phim ở trang danh mục đã mở; dùng API đã cấu hình, lưu cache JSON theo nội dung gốc. Tự động bật theo mặc định khi có provider/key, có thể tắt ở Cài đặt. Tạm dừng khi lỗi và thử lại ở lần quét kế tiếp; có thể tốn token. Chưa dịch toàn bộ thể loại và kho trực tuyến trong nền, chưa có hàng chờ bền vững.
- 04: Màn hình **Tải xuống** tự đọc manifest HTTPS hoặc các thẻ a có thuộc tính download, data-season, data-episode và link MP4. Chọn theo tập, phần hoặc toàn bộ danh sách tìm được. Nút chi tiết phim tự điền URL và thử đọc link. Chưa xác minh Hồng Quả có cung cấp định dạng này; không có API tải phim Hồng Quả đã kiểm chứng. Không vượt hạn chế truy cập, DRM hay mã hóa. Thử lại lỗi mạng/HTTP 5xx/429 tối đa ba lần; bỏ qua tập đã tải nếu biên nhận và hash khớp. Không có tải nối tiếp byte hoặc hàng chờ qua khởi động lại.
- 05: Mở rộng cửa sổ Cài đặt, thêm số tập tải đồng thời, mẫu tên tệp, gộp/xóa tập lẻ, thư mục FFmpeg và dịch lúc khởi động. Giữ Tùy chỉnh giao diện/API cũ. Chưa có lựa chọn chất lượng video nguồn, H.264/HEVC, số luồng mỗi tệp hoặc toàn bộ bố cục mẫu.
- 06: Tải xong từng phần thì gộp các tập được chọn theo thứ tự bằng FFmpeg stream copy, dùng FFprobe kiểm tra thời lượng và luồng, giải mã kiểm tra lỗi đầu ra rồi mới đổi tên tệp tạm thành file merged theo phạm vi tập và xóa tập lẻ nếu bật. Nếu codec không tương thích hoặc gộp lỗi, giữ tập lẻ. Không ghi đè video gộp cũ. Không tự chuyển mã khi lỗi, có gộp tệp MP4 thủ công và tải lại phần chưa hoàn thành. Cần công cụ FFmpeg/FFprobe riêng.
- 07: Tab Phim đã tải (toàn bộ thư mục kho nội bộ); chuột phải ảnh bìa/tên phim → Lấy số/Bỏ lấy số. Đổi thư mục thật, xem trước và xác nhận. Cùng bộ có chung số, dựa trên tên gốc với hậu tố phần rõ ràng; không có ID nhóm đã xác minh từ máy chủ. Nếu không xác định được phần hoặc có trùng tên, sẽ báo lỗi. Ví dụ `23. Nhật ký chuyển sinh S1`, `23. Nhật ký chuyển sinh S2`; bỏ lấy số về `Nhật ký chuyển sinh S1`, `Nhật ký chuyển sinh S2`. Phần mới của bộ còn có số dùng lại số đó. Chưa hỗ trợ chọn nhiều bộ độc lập một lần. Nên kiểm tra kỹ danh sách xem trước, nhất là phim trùng tên.

## FFmpeg và tải thử

Trong Cài đặt, chọn thư mục có `ffmpeg.exe` và `ffprobe.exe` mà bạn tin cậy và có quyền sử dụng (có thể dùng thư mục công cụ đã có trên máy). Nếu để trống, app tìm trong `ffmpeg` cạnh EXE. ZIP nguồn không kèm binary FFmpeg. FFprobe cần thiết để kiểm tra tập tải xuống, kể cả khi tắt gộp. Nếu để trống, app cũng thử tìm trên PATH.

Tại Tải video từ link, nhập tên tiếng Việt và mỗi dòng `số phần | số tập | URL HTTPS trực tiếp`, bấm Đọc danh sách link, chọn tập Ctrl/Shift hoặc Chọn hết, tải. Chỉ dùng video bạn có quyền tải. Các phần lưu thành thư mục riêng trực tiếp dưới kho nội bộ. Không cần API AI để tải link trực tiếp. Mặc định gộp và xóa tập lẻ bật theo yêu cầu; tắt xóa trong lần thử đầu để kiểm tra kết quả. Mỗi phạm vi chọn có một tên video gộp riêng. Chưa hỗ trợ tự nối các bản gộp cũ với tập mới. Không ghi đè video cũ.

## Kiểm tra

Máy tạo ZIP không có SDK .NET/Windows WPF; chưa chạy C# hoặc đóng gói. Đã kiểm tra cú pháp XML/XAML ở mức XML và rà soát tệp, thêm kiểm thử cho quy tắc số chung. GitHub Actions là bước kiểm tra build thực tế. Không cung cấp lời đảm bảo API Hồng Quả, kết quả tải hay tương thích giao diện trước khi kiểm tra. Xem `KIEM-TRA.txt` để biết các bước kiểm tra thủ công.
