# V1.2.2 Preview – Tải và gộp video

1. Trong Cài đặt chọn kho thử nghiệm và thư mục FFmpeg chứa ffmpeg.exe và ffprobe.exe. Nếu đã có HongguoWinUI 2.019, bộ công cụ của bạn nằm trong `current/convert` sau giải nén; chỉ sử dụng nếu bạn tin cậy bộ cài. Không cần chạy Hongguo Downloader. App cũng tìm trong thư mục ffmpeg cạnh EXE hoặc PATH khi để trống đường dẫn.
2. Từ kho Hồng Quả, mở chi tiết phim và nhấn **Tự lấy link tải / Tải phim**. App tự điền địa chỉ phim và thử đọc các link tải được công bố. Nếu nguồn không có link tải rõ ràng, app báo không tìm thấy. Không tự tạo URL giả và không trích luồng xem bị bảo vệ.
3. Có thể nhập URL manifest được cấp phép (HTTPS) vào ô nguồn rồi nhấn Tự lấy link tải. Định dạng manifest do bản này hỗ trợ:

```json
{"episodes":[{"season":1,"episode":1,"downloadUrl":"https://example.invalid/e1.mp4"},{"season":1,"episode":2,"downloadUrl":"https://example.invalid/e2.mp4"}]}
```

Đây là dữ liệu ví dụ, không phải URL hoạt động. Một trang HTML được hỗ trợ nếu công bố link MP4 theo mẫu `<a download data-season="1" data-episode="2" href="e2.mp4">Tải</a>`. Hoặc nhập link trực tiếp bằng cú pháp `1 | 2 | https://...`.
4. Điền tên phim tiếng Việt, chọn phần và tập; nhấn Tải tập đã chọn hoặc Tải tất cả phần có link. Tất cả chỉ có nghĩa là mọi link tìm thấy, không phải tất cả tập của nguồn nếu nguồn cung cấp thiếu. Tải song song theo cài đặt, kiểm tra FFprobe trước khi nhận tập. Thử lại tối đa ba lần cho lỗi mạng/5xx/429. Biên nhận hash giúp bỏ qua tập đã xác minh khi tải lại cùng URL. Nếu URL đổi hoặc tệp tồn tại không có biên nhận, báo lỗi thay vì ghi đè.
5. Gộp sau tải: FFmpeg nối theo thứ tự số tập và từng phần, ưu tiên stream copy. Tên file gộp ghi phạm vi tập; nếu các tập không tương thích thì dừng. Kiểm tra tổng thời lượng, luồng hình/tiếng và giải mã đầu ra trước khi xóa. Khi gộp hoặc ghi biên nhận thất bại, không tự xóa tập. Có thể tắt xóa để giữ cả bản gộp lẫn tập lẻ. Không tự nối các bản đã gộp với tập mới. Nếu thao tác bị ngắt giữa bước dọn tập, các tập chưa xóa vẫn được giữ; có thể dọn thủ công sau khi xác minh video gộp.
6. **Gộp video có sẵn**: chọn các MP4 cùng phần, xem thứ tự sắp xếp theo tên, chọn file đích mới, xác nhận có xóa hay không. Không chọn video đã gộp. Nên tắt xóa trong lần đầu thử.

## Giới hạn
- Chưa có API Hồng Quả tải trực tiếp đã kiểm chứng. Bộ đọc link chỉ hỗ trợ nguồn cho phép tải với định dạng nêu trên, không xử lý DRM, luồng mã hóa, HLS/DASH hoặc cơ chế ký request riêng.
- FFmpeg không kèm trong ZIP mã nguồn. Không cần Python. Chưa build WPF trên Windows ở môi trường tạo mã nguồn.
- Chưa có quản lý hàng chờ bền vững, resume byte, nhiều chất lượng, chuyển mã tự động khi codec không tương thích. Các tính năng giao diện khác được giữ từ V1.2.1; chưa kiểm thử hồi quy.
