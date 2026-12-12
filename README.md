# Kho Phim Manager V1.2.0-preview

**Bản mã nguồn thử nghiệm, không phải bản V1.2 đã hoàn tất hoặc đã được biên dịch.** Phát triển trên mã nguồn V1.1.1 (C#, WPF, .NET 10). Không bao gồm bộ máy, giấy phép hay file DLL của Hongguo Downloader mẫu. Các chức năng cũ được giữ trong mã nguồn nhưng chưa kiểm thử hồi quy trên Windows.

## Đóng gói trên GitHub (không cần cài Python hoặc .NET trên máy)

1. Giải nén ZIP. Tạo repository mới để thử nghiệm, ví dụ `Quanlykhophim-v12-preview`, hoặc tạo nhánh riêng và giữ bản V1.1.1.
2. Upload **nội dung** của ZIP vào thư mục gốc repo: `KhoPhimManager`, `Tests`, `README.md`, `README-v1.1.1.md`, `KIEM-TRA.txt`, `.gitignore` và `.github/workflows/build.yml`. Không đưa cả thư mục bao ngoài vào repo.
3. Nếu giao diện upload bỏ qua `.github`, dùng Add file → Create new file và nhập chính xác `.github/workflows/build.yml`, sao chép toàn bộ nội dung workflow từ ZIP rồi Commit. Workflow không dùng API Key cá nhân.
4. Vào Actions → Build Kho Phim Manager Windows → Run workflow → chọn nhánh mới → Run workflow. Nếu chạy theo push main/master, mở lượt chạy mới nhất.
5. Chỉ tải artifact `KhoPhimManager-v1.2.0-preview-Windows-x64` khi các bước test và publish đều xanh. Giải nén ZIP tải về (có thể có hai lớp ZIP), chạy `KhoPhimManager.exe` cùng toàn bộ DLL. Không tách riêng EXE. Nếu build đỏ, gửi nội dung lỗi đầu tiên ở Actions.
6. Không ghi đè bản V1.1.1 đang chạy. Tắt bản cũ, sao lưu `%LOCALAPPDATA%\KhoPhimManager` và **thử trên bản sao nhỏ của kho phim** trước, do chức năng đổi tên/xóa tệp có tác động thực tế. Cấu hình và bản dịch cũ dùng cùng thư mục LocalAppData. Không chạy song song hai phiên bản.

## Chức năng mới và phạm vi thực tế

- 01: Cửa sổ Khám phá Hồng Quả, đọc HTML công khai của các trang danh mục theo trang, gồm hoạt hình, người đóng và AI, lọc thử huyền huyễn, ảnh bìa/tên/số tập nếu nhận dạng được; lưu cache từng trang. **Chưa xác nhận parser trên HTML trực tiếp từ ứng dụng, chưa có toàn bộ kho phim, bộ lọc đầy đủ hay xác nhận số phần.** Ký hiệu S? là chưa xác định phần. Không giả định số phần từ số tập.
- 02: Cửa sổ chi tiết thử nghiệm, ưu tiên tên dịch rồi tên gốc; lấy mô tả và phần qua trình đọc dữ liệu công khai kế thừa V1.1.1. Nút Xem mở trang gốc. Chưa có dữ liệu điểm hot/lượt xem, chất lượng/size từng tập và giao diện đầy đủ như mẫu.
- 03: Dịch tự động cho kho nội bộ khi ứng dụng quét phim, và tên phim ở trang danh mục đã mở; dùng API đã cấu hình, lưu cache JSON theo nội dung gốc. Tự động bật theo mặc định khi có provider/key, có thể tắt ở Cài đặt. Tạm dừng khi lỗi và thử lại ở lần quét kế tiếp; có thể tốn token. Chưa dịch toàn bộ thể loại và kho trực tuyến trong nền, chưa có hàng chờ bền vững.
- 04: Màn hình **Tải video từ link** chỉ nhận liên kết HTTPS trực tiếp do người dùng có quyền tải cung cấp, chọn từng tập hoặc nhiều phần/toàn bộ danh sách. Chưa có API hoặc bộ kết nối tự lấy link tập từ Hồng Quả. Không vượt hạn chế truy cập, DRM hay mã hóa. Không có chức năng tải nối tiếp hoặc tự khôi phục hàng chờ.
- 05: Mở rộng cửa sổ Cài đặt, thêm số tập tải đồng thời, mẫu tên tệp, gộp/xóa tập lẻ, thư mục FFmpeg và dịch lúc khởi động. Giữ Tùy chỉnh giao diện/API cũ. Chưa có lựa chọn chất lượng video nguồn, H.264/HEVC, số luồng mỗi tệp hoặc toàn bộ bố cục mẫu.
- 06: Tải xong từng phần thì gộp các tập được chọn theo thứ tự bằng FFmpeg stream copy, dùng FFprobe kiểm tra thời lượng và luồng, giải mã kiểm tra lỗi đầu ra rồi mới đổi tên tệp tạm thành merged.mp4 và xóa tập lẻ nếu bật. Nếu codec không tương thích hoặc gộp lỗi, giữ tập lẻ. Không ghi đè video gộp cũ. Không tự chuyển mã khi lỗi, chưa có chế độ gộp lại/tải bổ sung. Cần công cụ FFmpeg/FFprobe riêng.
- 07: Tab Phim đã tải (toàn bộ thư mục kho nội bộ); chuột phải ảnh bìa/tên phim → Lấy số/Bỏ lấy số. Đổi thư mục thật, xem trước và xác nhận. Cùng bộ có chung số, dựa trên tên gốc với hậu tố phần rõ ràng; không có ID nhóm đã xác minh từ máy chủ. Nếu không xác định được phần hoặc có trùng tên, sẽ báo lỗi. Ví dụ `23. Nhật ký chuyển sinh S1`, `23. Nhật ký chuyển sinh S2`; bỏ lấy số về `Nhật ký chuyển sinh S1`, `Nhật ký chuyển sinh S2`. Phần mới của bộ còn có số dùng lại số đó. Chưa hỗ trợ chọn nhiều bộ độc lập một lần. Nên kiểm tra kỹ danh sách xem trước, nhất là phim trùng tên.

## FFmpeg và tải thử

Trong Cài đặt, chọn thư mục có `ffmpeg.exe` và `ffprobe.exe` mà bạn tin cậy và có quyền sử dụng (có thể dùng thư mục công cụ đã có trên máy). Nếu để trống, app tìm trong `ffmpeg` cạnh EXE. ZIP nguồn không kèm binary FFmpeg. Có thể tắt Gộp sau khi tải nếu chưa có công cụ.

Tại Tải video từ link, nhập tên tiếng Việt và mỗi dòng `số phần | số tập | URL HTTPS trực tiếp`, bấm Đọc danh sách link, chọn tập Ctrl/Shift hoặc Chọn hết, tải. Chỉ dùng video bạn có quyền tải. Các phần lưu thành thư mục riêng trực tiếp dưới kho nội bộ. Không cần API AI để tải link trực tiếp. Mặc định gộp và xóa tập lẻ bật theo yêu cầu; tắt xóa trong lần thử đầu để kiểm tra kết quả. Không tải bổ sung vào phần đã có merged.mp4.

## Kiểm tra

Máy tạo ZIP không có SDK .NET/Windows WPF; chưa chạy C# hoặc đóng gói. Đã kiểm tra cú pháp XML/XAML ở mức XML và rà soát tệp, thêm kiểm thử cho quy tắc số chung. GitHub Actions là bước kiểm tra build thực tế. Không cung cấp lời đảm bảo API Hồng Quả, kết quả tải hay tương thích giao diện trước khi kiểm tra. Xem `KIEM-TRA.txt` để biết các bước kiểm tra thủ công.
