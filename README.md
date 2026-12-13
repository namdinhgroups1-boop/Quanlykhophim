# Kho Phim Manager V2.3.6

**Nền mã nguồn: V2.3.5.** Chỉ sửa công cụ ghép video, hàng chờ, lớp tiến trình trên poster, thiết lập liên quan và icon. Các quy tắc quản lý phim, tab Video, nhóm phim, dịch/cache và đánh số giữ nguyên.

## Sử dụng ghép video

- Chọn Cài đặt → Ghép video → **Ghép nhanh (không mã hóa)**. Khi nâng cấp, chế độ cũ được chuyển về copy một lần, giữ đường dẫn FFmpeg và tùy chọn xóa nguồn. Chế độ mặc định chỉ dùng stream copy: không tự động mã hóa lại khi nguồn không tương thích. Vẫn kiểm tra codec, cấu hình luồng, time base, độ phân giải, âm thanh, dữ liệu cấu hình codec và các thông tin quan trọng. Không buộc `avg_frame_rate` giống hệt vì giá trị này phụ thuộc độ dài clip. Kiểm tra tối đa 3 FFprobe đồng thời; chỉ một tác vụ ghép. Bỏ bước `faststart` (không cần đọc/ghi lại toàn bộ đầu ra để chuyển MP4 moov ra đầu); file vẫn là MP4 tiêu chuẩn, phù hợp đọc cục bộ hoặc upload. Dung lượng copy thường gần tổng nguồn; từ chối đầu ra có kích thước vượt nguồn bất thường (ngưỡng 5% hoặc 2 MiB, lấy mức lớn hơn để cho phép container overhead). Không bảo đảm tốc độ cố định trên mọi ổ đĩa.
- Chuột phải poster → Ghép video; tiếp tục chọn nhiều poster khác để thêm hàng chờ. Tab Video cũng có menu ghép theo thư mục. Hàng chờ FIFO trong phiên chạy, không trùng đường dẫn, tự xử lý tiếp kể cả sau lỗi/hủy. Có Bỏ khỏi hàng chờ và Hủy ghép video; khi lỗi, có Ghép lại và tooltip nguyên nhân. Trạng thái chờ/tiến trình phần trăm xuất hiện giữa poster; chỉ cập nhật thành phần đang hiển thị, không nạp lại ảnh theo từng phần trăm. Thanh dưới tiếp tục hiển thị chi tiết. Hàng chờ trong RAM, không lưu qua lần đóng app; khi đóng lúc đang ghép, app hủy tác vụ đang chạy, bỏ các mục chờ và yêu cầu đóng lại sau khi hủy xong.
- Các thư mục đang chờ hoặc đang ghép được bảo vệ khỏi thao tác đổi tên của app; nếu cần đổi tên, bỏ mục chờ hoặc hủy tác vụ trước. Không khóa toàn bộ giao diện. Sau khi mỗi tác vụ kết thúc, chỉ đọc lại thư mục phim liên quan; nếu trùng với lượt quét đang chạy hoặc đường dẫn thay đổi, dùng cơ chế quét hiện có để đồng bộ lại. Không bổ sung bộ hẹn giờ quét mới.
- Nếu nguồn không tương thích, phần mềm báo lỗi và giữ nguyên nguồn, không tự mã hóa. Có thể chủ động chọn Mã hóa lại trong Cài đặt nếu cần, H.264/H.265 CPU/NVIDIA/Intel/AMD như cũ. Mục tiêu bitrate dựa trên dung lượng và thời lượng nguồn, dùng chung bitrate giữa các tập; bỏ mức GPU 5 Mbps cố định. Chế độ này vẫn có thể thay đổi chất lượng, kích thước/FPS, dung lượng và lâu hơn copy; không bảo đảm giữ nguyên chất lượng hoặc dung lượng. Khả năng GPU phụ thuộc driver và phần cứng.
- **An toàn:** giữ nguyên quy tắc không ghi đè, kiểm tra nguồn và đầu ra, tên file cuối, staging/rollback. Nếu bật Xóa video lẻ, vẫn giải mã kiểm tra toàn bộ đầu ra trước khi xóa; bước này có thể mất thời gian, đặc biệt phim dài. Giữ nguyên tùy chọn đã lưu; nếu muốn thử nhanh, nên thử trên bản sao và tắt xóa nguồn. Nếu tắt xóa, các tập lẻ vẫn còn cùng video hoàn chỉnh, nên số file và tổng dung lượng thư mục tăng; dung lượng riêng của file ghép copy vẫn gần tổng nguồn. Khi có nhiều track hoặc codec không tương thích, app báo lỗi thay vì bỏ luồng. Không động đến MP3/SRT/ảnh/JSON.
- Bộ cài FFmpeg đã tích hợp bản sửa đường dẫn tiếng Việt (giải nén bằng đối số tương đối, ưu tiên 7-Zip). Nếu đã cài FFmpeg, chọn thư mục bin hiện tại trong Cài đặt; không cần tải lại. Nếu dùng mặc định tools/ffmpeg/bin và giải nén bản app mới vào thư mục khác, có thể chép cả thư mục tools/ffmpeg từ bản đã cài hoặc chọn đường dẫn cũ. Không kèm binary trong ZIP source.

## Icon và đóng gói

Icon mặc định là tam giác Play cam #FF6500, nền trong suốt, ICO gồm 16/24/32/48/64/128/256. Icon tùy chỉnh cá nhân được giữ nguyên; nếu đang dùng icon riêng, vào Cài đặt → Tùy chỉnh giao diện → Biểu tượng → Khôi phục icon mặc định, lưu lại. Shortcut/Taskbar đã ghim có thể cần tạo lại hoặc bỏ ghim rồi ghim EXE mới để Windows cập nhật cache.

Upload toàn bộ source và workflow `.github/workflows/build.yml` vào repository như trước. Actions chạy test C# và test ghép thật trên Windows rồi publish Artifact `KhoPhimManager-v2.3.6-Windows-x64`. Giữ bản ổn định và thử trên bản sao kho phim trước. Kiểm tra tĩnh đã qua; thử lệnh FFmpeg copy Linux thành công, chưa chạy .NET/WPF, chưa đo hiệu năng trên Windows. Xem KIEM-TRA.txt.

---

# Kho Phim Manager V2.3.5

**Nền mã nguồn V2.3.4.** Giữ nguyên các cơ chế quản lý phim, dịch/Cache, bố cục ảnh bìa, đánh số độc lập theo tab và dồn số tuần tự của V2.3.3/V2.3.4. Chỉ sửa cách ghép hàng trong tab Video và bổ sung tác vụ ghép MP4.

## Tab Video

- Giữ 7 cột No – Video – Size – Mp3 – Size – SRT – Path. Ghép theo thư mục thực tế, không bắt buộc tên gốc giống nhau. Mỗi thư mục có số hàng bằng max(số MP4, số MP3, số SRT). Ưu tiên file trùng stem, sau đó điền những vị trí trống theo tên tự nhiên; không ghép khác thư mục. Không lặp file, không bỏ file lẻ. Các hàng vẫn là file thật, chỉ ghép cách hiển thị.
- Giữ rút gọn giữa tên, điều chỉnh cột/sort, chọn ô, Ctrl+A/Ctrl+C và kéo FileDrop Copy của V2.3.4. Không quét thêm ổ đĩa để ghép hàng.

## Ghép video

1. Cài FFmpeg một lần: trong thư mục bản chạy sau khi giải nén, nhấn đúp `Cai-FFmpeg.cmd`. Script tải trực tiếp bản GPL Full Windows x64 từ Gyan.dev, xác minh SHA256 theo nguồn phát hành, kiểm tra x264/x265 và tên 6 encoder phần cứng, giữ tài liệu/giấy phép đi kèm. Không ghi đè bản cài cũ. Nếu đã có FFmpeg, chọn thư mục chứa `ffmpeg.exe` và `ffprobe.exe` trong Cài đặt; để trống thì dùng `tools/ffmpeg/bin`. Nếu máy không giải nén được .7z bằng tar.exe, cài 7-Zip và chạy lại. Script không cần quyền quản trị nhưng thư mục bản chạy cần ghi được.
2. Cài đặt → Ghép video: mặc định ưu tiên stream copy (không mã hóa), khi không tương thích sẽ mã hóa theo H.264/H.265 và encoder Auto/CPU/NVIDIA/Intel/AMD. Auto thử chạy encoder, ưu tiên GPU khả dụng, nếu mã hóa GPU lỗi thì thử CPU một lần. Encoder phần cứng phụ thuộc phần cứng và driver thực tế. Có thể chọn luôn mã hóa lại. Khi mã hóa lại, lấy kích thước/FPS của tập đầu, làm tròn kích thước chẵn, giữ tỷ lệ hình bằng đệm viền; âm thanh AAC stereo 48 kHz, thêm khoảng im lặng nếu tập thiếu audio nhưng bộ có audio. Mã hóa lại có thể thay đổi chất lượng/màu sắc; không cam kết giữ HDR, đa âm thanh hoặc metadata phụ. Để tránh bỏ mất luồng, phiên bản này từ chối MP4 có hơn một luồng hình, hơn một luồng tiếng hoặc luồng phụ.
3. Chuột phải ảnh bìa hoặc dòng tại tab Video → **Ghép video**. Chỉ khả dụng khi có ít nhất 2 MP4 trong đúng thư mục đó (không gộp xuyên thư mục con). Sắp xếp theo tên tự nhiên Windows 1,2,...,10. Tất cả MP4 trực tiếp trong thư mục là đầu vào: hãy kiểm tra thư mục không chứa trailer/clip không liên quan. File đích đặt theo tên thư mục bỏ số xếp hàng và X/Y, giữ đuôi S. Nếu đích đã tồn tại, từ chối ghi đè. Không ghép SRT/MP3 vào video.
4. Tiến trình ở thanh dưới, có phần trăm và Hủy; chỉ một job tại một thời điểm, subprocess ưu tiên thấp hơn bình thường, mã hóa CPU giới hạn luồng. Không khóa toàn bộ cửa sổ; tạm chặn đổi tên/di chuyển hoặc sao chép file thuộc phim đang ghép, tạm chặn mở Cài đặt. Vẫn dùng tab và danh sách phim khác. Kết thúc dùng một yêu cầu cập nhật kho hiện có, không tạo watcher/poll mới. Nếu đang có thao tác dồn số chạm vào phim đang ghép, thao tác đó có thể dừng trước thư mục đang dùng; không cố đổi đường dẫn.
5. Mặc định **không xóa video lẻ**. Bật tùy chọn xóa trong Cài đặt nếu muốn chỉ còn file hoàn chỉnh. Đầu ra phải qua FFprobe (luồng và thời lượng), và nếu bật xóa, phải giải mã toàn bộ qua FFmpeg không lỗi. File tạm có đuôi .tmp trong thư mục riêng; xuất bản bằng đổi tên không ghi đè. Kiểm tra danh sách nguồn, kích thước, thời gian sửa và dung lượng trống. Sau khi kiểm tra mới di chuyển nguồn vào vùng tạm rồi xóa; nếu di chuyển nguồn thất bại, thử phục hồi tên trước khi báo lỗi. Hủy/lỗi trước khi công bố không xóa nguồn. Nếu bị ngắt điện trong lúc dọn nguồn hoặc khôi phục lỗi, có thể còn `.kpm-merge-*` với các file `.source` trong thư mục phim: giữ nguyên, kiểm tra đầu ra, đổi tên bỏ `.source` để phục hồi nếu cần; không tự động xóa vùng phục hồi. Không đụng tới SRT, MP3, ảnh bìa, JSON.

**FFmpeg được cài trực tiếp từ nhà cung cấp bằng script, không được đóng sẵn vào ZIP ứng dụng hoặc ZIP mã nguồn.** Giữ bản GPL và giấy phép của nhà cung cấp; nếu tự phân phối lại binary thì cần thực hiện nghĩa vụ giấy phép tương ứng. Workflow tải cùng bộ công cụ lên runner riêng để kiểm thử, không chép binary vào artifact ứng dụng.

## Đóng gói

- Sao lưu kho phim và `%LOCALAPPDATA%\KhoPhimManager`, giữ V2.3.3/V2.3.4 làm mốc. Giải nén source, upload toàn bộ `KhoPhimManager`, `Tests`, `README.md`, `KIEM-TRA.txt`, `Cai-FFmpeg.cmd`, `Cai-FFmpeg.ps1` và `.github/workflows/build.yml` vào đúng cấp repository. Hai file cài FFmpeg ở thư mục gốc là bắt buộc cho workflow. Nếu cần, thay workflow hiện có bằng YAML đi kèm.
- GitHub Actions → Build Kho Phim Manager Windows → Run workflow. Kiểm tra FFmpeg GPL, chạy test hồi quy và test ghép thực bằng CPU (ghép nhanh, nguồn khác thông số, không ghi đè, lỗi nguồn, hủy), rồi publish Windows x64. Nếu bước tải hoặc test/build lỗi thì không có artifact.
- Tải `KhoPhimManager-v2.3.5-Windows-x64`, giải nén vào thư mục mới. Chạy `Cai-FFmpeg.cmd` một lần hoặc dùng đường dẫn FFmpeg đã có, sau đó chạy KhoPhimManager.exe. Thử trên bản sao, trước hết để tùy chọn xóa nguồn tắt. Các chức năng ngoài ghép video không yêu cầu FFmpeg.
- Kiểm tra đã làm trong môi trường Linux: XML/XAML/csproj, YAML, ZIP; chạy thực các lệnh FFmpeg/FFprobe tương ứng với ghép copy và mã hóa x264/x265 trên video mẫu (bao gồm đường dẫn có dấu nháy, tập khác kích thước/không audio, giải mã kết quả). Chưa chạy mã C#/.NET, chưa build WPF và chưa kiểm thử GPU/driver trên Windows. Test C# mới sẽ được chạy trong workflow; không coi kiểm tra lệnh Linux là nghiệm thu phần mềm Windows.

---

# Kho Phim Manager V2.3.4

**Nền mã nguồn: V2.3.3 đã được người dùng xác nhận chạy mượt.** Chỉ sửa danh sách file, bổ sung MP3 vào dữ liệu lần quét hiện có. Không thay đổi thuật toán dịch, xếp hàng, chuyển tab, dồn số, đồng bộ tên, Cache hay bố cục ảnh bìa.

## Thay đổi V2.3.4 (ưu tiên hơn các mô tả lịch sử bên dưới)

- Bỏ tab Phụ đề riêng; tab **Video** tổng hợp MP4, MP3 và SRT của phim Chưa thực hiện, kể cả trong thư mục con. Bảy cột cố định: **No – Video – Size – Mp3 – Size – SRT – Path**. No lấy từ thư mục phim cấp đầu; phim chưa đánh số để trống. Size tương ứng riêng với MP4/MP3, Path là thư mục chứa file thực tế. Không làm thay đổi số lượng/dung lượng video trên ảnh bìa khi có MP3/SRT.
- Ghép các file có cùng tên trước phần mở rộng và cùng thư mục thực tế, không phân biệt hoa thường của đuôi file. Không đoán ghép các tên khác nhau: file thiếu cặp xuất hiện riêng trên dòng với ô trống. Trường hợp tên trùng mơ hồ trên ổ phân biệt hoa thường cũng hiển thị riêng. Không tạo/chuyển đổi/xóa file.
- Kéo mép tiêu đề để thay đổi độ rộng; nhấn đúp mép tiêu đề dùng Auto của DataGrid; nhấn tiêu đề để sắp xếp và đảo chiều. Sắp xếp số và dung lượng bằng giá trị số; tên/đường dẫn theo so sánh tên tự nhiên của Windows. Ô thiếu file/số đứng cuối; mặc định No tăng dần, sau đó phần S. Lưu độ rộng và kiểu sắp xếp vào settings hiện có khi lưu/thoát bình thường.
- Tên Video/Mp3/SRT và Path một dòng, rút gọn ở giữa bằng `...` khi cột hẹp, ưu tiên giữ số phần và đuôi file, tooltip luôn có tên đầy đủ. Nếu cột quá hẹp không đủ chỗ cho cả hậu tố, chỉ giữ phần đuôi có thể chứa hoặc dấu ba chấm. Không thay đổi dữ liệu thật.
- **Chọn ô tên file**, không chọn toàn bộ dòng: Ctrl/Shift để chọn nhiều, Ctrl+A chọn tất cả file không trống trong cột Video/Mp3/SRT hiện hành; Ctrl+C hoặc chuột phải Sao chép tệp, dán vào Explorer. Kéo từ ô đã chọn sẽ gửi FileDrop với chính các file đang chọn (Copy). Các cột No/Size/Path không tạo file payload. Có thể chọn ô thuộc nhiều loại nếu muốn; Shift chọn dải ô theo cơ chế DataGrid. Nhấn đúp ô tên để mở file, nhấn đúp Path hoặc chuột phải để mở thư mục. Ứng dụng đích phải hỗ trợ loại file/kéo thả tương ứng. Dán trước khi chuyển/đổi tên thư mục, vì clipboard giữ đường dẫn gốc.
- Dùng inventory trong bộ nhớ lấy từ lần quét chung, không thêm watcher, poll, ffprobe hay thumbnail; không quét ổ đĩa khi sắp xếp/đổi độ rộng. DataGrid bật virtualization hàng/cột và recycling. Không đổi file gốc khi thao tác danh sách. Kiểm tra đường dẫn và tạm chặn sử dụng file khi đang giao dịch đổi tên, kế thừa cơ chế an toàn V2.3.3.

## Đóng gói V2.3.4

1. Giữ bản chạy/mã nguồn V2.3.3 và sao lưu `%LOCALAPPDATA%\KhoPhimManager`. Thử trên bản sao kho phim. Không chạy nhiều bản đồng thời.
2. Giải nén, tải đè thư mục `KhoPhimManager`, `Tests`, README.md, KIEM-TRA.txt và `.github/workflows/build.yml` vào đúng cấp repository. Hai file C# mới về MiddleEllipsis và file MediaInventory.cs phải được upload cùng mã nguồn. Giữ Assets/app.ico. Nếu không upload được `.github`, dán nội dung YAML kèm theo vào workflow hiện có.
3. Actions → Build Kho Phim Manager Windows → Run workflow trên commit mới. Workflow chạy console tests trước publish. Nếu test/build thất bại, không tạo artifact.
4. Tải `KhoPhimManager-v2.3.4-Windows-x64`, giải nén vào thư mục mới, chạy `KhoPhimManager.exe`. Kiểm tra cột, thu nhỏ/mở rộng, chọn nhiều ô, kéo thả MP4/MP3/SRT, đóng/mở lại và kiểm tra chức năng kho phim cũ.

Chưa chạy bộ test C# hoặc build WPF trong môi trường hiện tại (không có .NET SDK/Windows). Kiểm tra tĩnh không thay thế cho build hoặc chạy thực tế.

---

# Tài liệu lịch sử V2.3.3 và trước đó
Nội dung cũ về hai tab file, cách hiển thị file và artifact được thay bằng V2.3.4 ở trên. Các quy tắc quản lý phim V2.3.3 vẫn giữ nguyên.

# Kho Phim Manager V2.3.3

**Nền mã nguồn: V2.3.2.** Ưu tiên thao tác nền, dữ liệu nhất quán, không khóa toàn bộ giao diện.

## Thay đổi V2.3.3 (ưu tiên hơn mọi mô tả cũ bên dưới)

- Ba tab phim đánh số riêng: `23. Tên phim S4`, `Y - 23. Tên phim S4`, `X - 23. Tên phim S4`. Cùng số ở hai tab KHÔNG phải căn cứ để ghép phim. Cùng số trong cùng tab vẫn được coi là cùng bộ; thông tin gốc, ID và hậu tố phần giúp nhận diện các phần ở tab khác.
- Nhấn Đã thực hiện / Chưa thực hiện / Không thực hiện: chuyển tất cả các phần nhận diện được của bộ phim, kể cả phần chưa đánh số. Cấp số đích lớn nhất + 1. Nếu toàn bộ bộ đã ở tab đích, không làm gì. Nếu chỉ một số phần đã ở đích, chuyển cả bộ sang số đích mới, vị trí cũ tại đích có thể trống.
- Sau khi chuyển, chỉ dồn số các tab nguồn đã giải phóng số: xử lý một nhóm số mỗi lần trên worker, lưu sau từng nhóm, làm mới giao diện có giới hạn. Không đổi tên MP4/SRT khi chỉ đổi số hoặc trạng thái. Không hỏi xác nhận hoặc hiện hộp thoại thành công. Bỏ xếp hàng thông thường vẫn giữ lỗ số; xếp hàng dùng số trống nhỏ nhất tại tab hiện tại, phần mới nhập cùng bộ dùng số đã có trong tab.
- Nếu một bước dồn số gặp khóa/quyền truy cập/trùng tên: dừng, hoàn tác riêng bước lỗi nếu có thể, giữ các bước đã hoàn thành và thông báo ở dòng trạng thái. Có thể còn số trống; xếp hàng sau đó có thể dùng số trống. Không có tiến trình dồn số ngầm chạy liên tục. Không tắt cưỡng bức ứng dụng lúc đang đổi tên.
- Tương thích dữ liệu cũ: trạng thái lưu cũ vẫn được dùng nếu chưa có tiền tố. Tự bổ sung Y cho thư mục Đã thực hiện chưa có Y, theo lượt quét nền thông thường, giữ nguyên số đang có. Thư mục X cũ và phim chưa có số không được tự ý đánh số; có thể dùng Xếp hàng. Tên thư mục có X/Y được nhận diện đúng tab; nếu bỏ tiền tố đã ghi nhận trước đó bằng Explorer thì phim trở về Chưa thực hiện. Không sửa quy tắc suy luận phần S.
- Tab **Video**: toàn bộ MP4 trong Phim chưa thực hiện, gồm thư mục con; tab **Phụ đề**: tương tự với SRT. Danh sách gồm tên, dung lượng, thư mục; tìm kiếm; chọn nhiều Ctrl/Shift, Ctrl+A, Ctrl+C để sao chép tệp vào clipboard, dán trong Explorer. Kéo thả FileDrop (Copy), nhấn đúp mở bằng ứng dụng mặc định, chuột phải sao chép/mở thư mục. Chỉ nguồn thực tế, không tạo bản sao hoặc thumbnail, không chạy ffprobe, không đọc nội dung SRT. Không phải mọi giao diện YouTube Studio/phần mềm đều nhận kéo thả nhiều tệp; ứng dụng đích quyết định. Dán trước khi đổi tên/chuyển phim vì clipboard chứa đường dẫn nguồn.
- Tận dụng lần quét kho đang có, không thêm watcher/poll cho các tab file. Các danh sách dùng Virtualization/Recycling; chuyển tab và cuộn vẫn sử dụng được khi dồn số, nhưng các lệnh đổi tên và sử dụng file được tạm chặn trong lúc đường dẫn đang thay đổi.

## Đóng gói V2.3.3

1. Sao lưu kho thử và `%LOCALAPPDATA%\KhoPhimManager` (settings, cache) trước khi nâng cấp. Không chạy nhiều bản đồng thời.
2. Giải nén mã nguồn, tải đè `KhoPhimManager`, `Tests`, README.md, KIEM-TRA.txt và `.github/workflows/build.yml` vào repository ở đúng cấp thư mục. Giữ file Assets/app.ico. Nếu upload bằng giao diện GitHub không tải được `.github`, sửa workflow bằng tay từ bản YAML kèm theo.
3. Actions → Build Kho Phim Manager Windows → Run workflow trên commit mới. Workflow chạy bộ kiểm thử console và chỉ đóng gói nếu test/build thành công.
4. Tải artifact `KhoPhimManager-v2.3.3-Windows-x64`, giải nén ZIP trong nếu có, chạy `KhoPhimManager.exe` ở thư mục mới. Thử chuyển tab, xếp hàng, bỏ xếp hàng, kéo thả MP4/SRT và kiểm tra file gốc trước khi sử dụng kho chính.

Môi trường phát triển hiện tại không có .NET SDK/WPF Windows: chưa chạy bộ test C# hoặc build/đo hiệu năng trên Windows. Không bảo đảm xử lý được thư mục bị chương trình ngoài khóa hoặc quyền truy cập bị từ chối. Khi hạ phiên bản, bản cũ không hiểu tiền tố Y/số riêng theo tab; sao lưu cả cấu trúc tên thư mục và settings, không chỉ EXE.

---

# Tài liệu lịch sử V2.3.2 và trước đó
Các quy tắc cũ về dồn số, tiền tố, tab, cách chuyển trạng thái và tên artifact trong phần lịch sử đã được thay bằng quy tắc V2.3.3 bên trên.

# Kho Phim Manager V2.3.2 — thao tác trực tiếp, giữ số trống

## Thay đổi chính
- Không dồn số. Xếp hàng lấy số trống nhỏ nhất, hoặc giữ số hiện tại nếu đã có số và không còn khoảng trống. Phần mới chưa đánh số chỉ lấy số của bộ khi được xếp hàng. Bỏ xếp hàng/Không thực hiện chỉ bỏ số của phim liên quan, không đổi số các phim khác. Xóa trạng thái dồn số đang chờ từ bản cũ khi đọc cài đặt.
- Không hỏi xác nhận Xếp hàng, Bỏ xếp hàng, Đồng bộ name hoặc chuyển trạng thái. Lỗi hiển thị ở dòng trạng thái cuối cửa sổ (di chuột để đọc đầy đủ). Không vô hiệu hóa toàn bộ kho phim. Giữ màu nền theo theme, dùng ListBox template riêng giữ virtualization/recycling.
- Xếp hàng và chuyển trạng thái chỉ đổi tiền tố thư mục, giữ nội dung tên, số phần và MP4. Chỉ kiểm tra danh sách thư mục cấp đầu khi cần cấp số hoặc tìm các phần liên quan; không quét video của các phim đã biết. Sau giao dịch cập nhật các bản ghi và cache ảnh, không chủ động quét lại toàn bộ kho. Đồng bộ Windows vẫn sử dụng watcher và quét định kỳ cũ.
- Đồng bộ name lấy tên thực tế của phần đã chọn, giữ số/S/X của từng phần, đồng bộ thư mục và MP4; không gọi API. MP4 nhiều tập giữ số nhận diện để tránh đè. Tiếp tục kiểm tra đích, thử lại lỗi chia sẻ và hoàn tác khi đổi tên thất bại.
- Chuột phải ảnh bìa → Dịch lại tên phim. Gửi tên Trung gốc đến API đã cấu hình, chỉ dịch tên, không dịch mô tả, bỏ cache cũ cho lần gọi này. Áp dụng cho phần chọn; giữ số/S/X và cập nhật folder/MP4. Có thể dùng Đồng bộ name cho các phần còn lại. Lỗi API hoặc tên đã bị sửa trong lúc chờ thì giữ tên cũ. Cần có API Key, model và tên gốc. Không ghi đè tên người dùng khi dịch tự động.
- Đổi tên tự động chạy trên luồng nền, chờ quét/đọc ảnh đang thực hiện trước khi đổi tên. Chỉ chặn lệnh thay đổi kho trùng nhau; cuộn, tìm kiếm và chuyển tab vẫn khả dụng. Giữ cơ chế dịch trước, cache, ảnh bất đồng bộ, bố cục và chức năng của V2.3.1.

## Kiểm tra trên Windows trước khi dùng kho thật
1. Sao lưu kho và `%LOCALAPPDATA%\KhoPhimManager`. Không chạy hai phiên bản cùng lúc.
2. Chạy GitHub Actions trên commit mới, bước Test library and settings và Build phải xanh. Thử trên bản sao kho phim.
3. Chuyển phim có số vào Không thực hiện: chỉ phim đó mất số, các phim sau giữ số, không có hộp thoại dồn số. Xếp hàng phim khác: nhận số trống. Thử Bỏ xếp hàng, xếp hàng lại và phần mới chưa có số.
4. Trong lúc đổi tên, thử cuộn/chuyển tab; nền không trắng, không có OK/Cancel. Thử Đồng bộ name, kiểm tra tên folder và MP4, số/S/X và trạng thái. Thử Dịch lại tên phim với API hợp lệ và lỗi API; xác nhận mô tả cũ không mất.
5. Thử đổi tên ngoài Windows, khởi động lại, kiểm tra tên không bị ghi đè. Nếu thư mục bị khóa bởi chương trình ngoài hoặc quyền Windows không cho đổi tên, đọc dòng trạng thái và kiểm tra đường dẫn; không xóa dữ liệu để xử lý lỗi.

Bản mã nguồn đã kiểm tra tĩnh; chưa chạy .NET SDK, chưa biên dịch hoặc kiểm thử WPF trên Windows trong môi trường tạo gói. Các test hồi quy được chạy trước publish trên GitHub Actions. Không khẳng định tốc độ hay lỗi khóa được giải quyết trên mọi máy khi chưa kiểm thử thực tế.

---

# Kho Phim Manager V2.3 — cập nhật

## 8 nhóm yêu cầu V2.3

- Thanh cuộn: áp dụng trực tiếp mẫu mảnh cho ScrollBar do Windows tạo trong các template; nâng cấp cài đặt cũ về mặc định 4 DIP.
- Chuyển trạng thái và xếp hàng: đọc lại đường dẫn thật, tạm ngừng theo dõi thư mục trong giao dịch, hủy lượt quét cũ, giữ trạng thái và tên đã xác nhận sau khi đổi tên; báo lỗi nếu thư mục/tệp đang bị khóa.
- Xếp hàng lại: chọn số trống nhỏ nhất nếu có trong dãy hiện tại; sau khi chuyển số, dồn phần còn lại. Nếu số trống ở sau số cũ, số cuối cùng của phim có thể dịch lên do quy tắc dồn số. Nếu dãy liên tục, giữ nguyên số cũ.
- Ngôi sao vàng phân cách nhóm phim ở khoảng trống hiện có; ở đầu dòng mới không chèn sao vào vùng ảnh.
- Chuột phải trên tên → Sửa tên; Enter lưu, Esc hoặc rời ô hủy; chuột phải ảnh → Xếp hàng/Bỏ xếp hàng.
- Phần phim mới không tự nhận số. Chọn Xếp hàng trên phần mới mới đồng bộ số của bộ đã có; xếp hàng lại phần đã có số không kéo theo phần mới.
- Nhãn S1/S2... góc dưới trái, số video góc dưới phải; dùng chung định dạng. Nhãn co nhỏ trong chế độ danh sách.
- Dòng số video và dung lượng chuyển đỏ khi có trên một video.

## Kế thừa V2.2

- Dồn số sau khi bỏ xếp hàng/chuyển sang Không thực hiện. Các mùa còn giữ số thì chưa giải phóng. Không đổi tên MP4 chỉ vì thay đổi số.
- Nhóm phim theo số đầu tên; bố cục lưới nhiều nhóm trên một hàng, khoảng cách giữa nhóm bằng 3 lần khoảng cách poster; giữ danh sách khi zoom nhỏ nhất.
- Cỡ chữ tên phim và tab đồng nhất, mặc định 13 DIP, chữ thường. Thanh cuộn mặc định 4 DIP, có thể tùy chỉnh.
- Mô tả hiển thị tối đa 4 dòng theo chiều rộng, có Xem thêm/Thu gọn, sao chép đầy đủ.
- Ghi nhớ tên thư mục đã đồng bộ theo ID ổ đĩa (Windows) hoặc ID phim. Đổi tên từ Explorer hoặc trong ứng dụng không bị cache ghi đè. Tự động dịch tiếp tục lưu kết quả riêng.
- Giữ cache, xử lý ảnh bất đồng bộ, virtualized/recycled rows, các chức năng V2.1. Sắp xếp phim chưa đánh số theo ngày tạo thư mục như V2.1.
- Giữ số trước vị trí được giải phóng; không tự đặt lại toàn bộ kho từ 1. Các số trống từng giải phóng được lưu từ V2.1 sẽ được dồn ở lần quét thành công đầu tiên. Nếu đã chỉnh tên khi chưa cài V2.3 và không có lịch sử, không thể luôn phân biệt với tên chưa dịch; hãy sửa lại một lần nếu cần.
- Nên sao lưu kho phim và `%LOCALAPPDATA%\KhoPhimManager` trước khi nâng cấp. Kiểm tra build/test trên GitHub Actions trước khi dùng kho thật.

## Hướng dẫn và thông tin các bản trước

# Kho Phim Manager v2.1 — mã nguồn

## V2.1 — 10 yêu cầu
- Đổi tên MP4 đơn/đã gộp theo tên phim và S1/S2..., bỏ số xếp hàng và tiền tố X. Khi có nhiều tập, giữ số tập/tên riêng, chỉ bỏ tiền tố xếp hàng nhận diện được và đổi phần tên phim nếu nhận diện rõ. Không mã hóa lại hay xóa video. Kiểm tra trùng đích và thử hoàn tác nếu lỗi.
- Phim chuyển Không thực hiện tự bỏ số, thêm `X - `; số giải phóng được dồn theo quy tắc V2.3 khi không còn phần nào giữ số đó. Chuyển lại trạng thái khác bỏ X, không tự xếp hàng.
- Menu chuột phải chỉ có Xếp hàng/Bỏ xếp hàng, bỏ cột icon trắng. Cài đặt chính nằm trong vùng làm việc; tùy chỉnh giao diện/dịch thuật cũng nằm trong vùng làm việc; hộp chọn màu và chọn tệp vẫn là công cụ riêng.
- Tiêu đề Việt trong chi tiết: 17.4 DIP thay cho 29 (giảm 40%). Mô tả có icon sao chép; bỏ khối Ở máy này; icon sao chép poster gốc ở góc dưới phải. Chuyển S1/S2 đã tải ngay trong cùng cửa sổ; phần chưa tải vẫn mở trang gốc.
- Mỗi bộ một hàng, phần theo S tăng dần, cuộn ngang với bộ nhiều phần; số thứ tự tăng dần, phim chưa có số theo ngày tạo thư mục của phần sớm nhất (mới trước). V2.0 không lưu thời điểm tải thực tế nên ngày tạo thư mục là mốc gần đúng. Áp dụng ba tab kho nội bộ hiện có; thiết lập sắp xếp Explorer cũ được giữ để tương thích nhưng không chi phối thứ tự mới.
- Giữ nguyên cache dịch trên đĩa, dịch tự động, tải ảnh bất đồng bộ, giới hạn 4 tác vụ và virtualization/recycling. Thêm bộ đệm RAM giới hạn và cập nhật từng hàng để giảm việc tải lại.

**An toàn:** Sao lưu kho phim và `%LOCALAPPDATA%\KhoPhimManager` trước khi chạy, thử trên bản sao. Không chạy nhiều phiên bản đồng thời hoặc khi phần mềm khác đang tải/gộp/xử lý phim. Chưa kiểm thử Windows thực tế.

## Đóng gói trên GitHub (không cần cài phần mềm lập trình)

1. Giải nén ZIP mã nguồn. Tạo repo mới tại https://github.com/new, tên `KhoPhimManager` (Public hoặc Private). Có thể tích Add a README file để có nhánh main.
2. Mở repo → Code (Mã) → Add file (Thêm tệp) → Upload files (Tải tệp lên). Kéo **nội dung bên trong** thư mục mã nguồn (thư mục `KhoPhimManager`, `Tests`, tệp `README.md`) vào, không kéo cả thư mục bọc ngoài. Commit changes (Cam kết thay đổi). Gitignore là tùy chọn.
3. Nếu `.github` bị báo ẩn, bỏ qua khi tải. Trên repo chọn Add file → Create new file (Tạo tệp mới). Nhập tên `.github/workflows/build.yml`. Mở tệp `build.yml` trong `.github/workflows` ở máy bằng Notepad (hoặc dùng bản workflow tải riêng), sao chép toàn bộ rồi dán vào GitHub. Commit changes. Cần đặt đúng ở thư mục gốc repo, không đặt trong `KhoPhimManager/`.
4. Vào tab Actions (Hành động) → Build Kho Phim Manager Windows. Workflow tự chạy khi push lên main/master. Hoặc bấm Run workflow → chọn main → Run workflow. Nếu repo mới bị tắt Actions, bật trong Settings → Actions → General theo quyền repo.
5. Mở lượt chạy. Bước test phải thành công trước khi build. Khi toàn bộ lượt chạy xanh, kéo xuống Artifacts (Tệp tạo tác) → `KhoPhimManager-v2.3.2-Windows-x64`.
6. Giải nén ZIP tải về. GitHub có thể bọc thêm một ZIP bên ngoài: giải nén tiếp `KhoPhimManager-v2.3.2-win-x64.zip`. Chạy `KhoPhimManager.exe` trong thư mục đã giải nén. **Không tách riêng EXE khỏi các DLL cùng thư mục.** Không cần cài .NET hay Python vì gói tự chứa runtime. Đây là bản portable, không phải Setup.exe. Bản chưa ký số; kiểm tra nguồn và không tắt bảo mật Windows.

Nếu build lỗi, mở bước màu đỏ, sao chép phần log lỗi đầu tiên (có tên tệp và số dòng) để sửa chính xác. Không tự thay phiên bản SDK hoặc thư viện hàng loạt.

## Nâng cấp từ V2.0 đang chạy ổn

1. Thoát phiên bản đang mở. Mở Win+R, nhập `%LOCALAPPDATA%\KhoPhimManager`, sao lưu toàn bộ thư mục này ra nơi khác (đặc biệt settings.json và settings.json.bak). Không xóa dữ liệu kho phim.
2. Trong repo `Quanlykhophim` hiện tại, tải đè toàn bộ nội dung thư mục `KhoPhimManager`, `Tests`, `README.md`, `KIEM-TRA.txt` từ ZIP v2.3.2, đúng cấp thư mục. Các file C# mới và thư mục `Assets` phải có đầy đủ. Giữ nguyên `.gitignore` cũ hoặc bỏ qua nếu không có.
3. Mở `.github/workflows/build.yml` đang có trên repo, nhấn Edit, dán nội dung file workflow v2.3.2 trong ZIP (hoặc bản tải riêng), commit. Nếu workflow chưa tồn tại thì tạo theo bước 3 ở trên.
4. Chạy Actions trên commit mới nhất (không Re-run jobs của commit cũ). Khi thành công tải artifact v2.3.2; giải nén vào thư mục MỚI, không ghi đè bản đang chạy. Chạy v2.3.2. Ứng dụng dùng cùng LocalAppData và cùng định danh phim như V2.0. Không chạy hai bản đồng thời. Nếu muốn quay về bản cũ, đóng v2.3 rồi phục hồi bản sao lưu cài đặt nếu cần.

## Tính năng v1.1.1 (yêu cầu 1–13)

- Cài đặt → Tùy chỉnh giao diện, biểu tượng và dịch thuật. Tab Giao diện: màu #RRGGBB, chiều rộng thanh bên, bo góc, khoảng cách ảnh, cỡ chữ, số dòng, độ tối hover, hiển thị số video/dung lượng/trạng thái phát hành, màu Tooltip và nút khôi phục mặc định. Áp dụng rồi Lưu cài đặt ở cửa sổ chính; không cần build lại khi đổi các thông số này. Một số màu phụ và icon chức năng giữ cố định để dễ nhận diện.
- Tab Biểu tượng: chọn ICO/PNG/JPG, xem trước, chuyển thành ICO và lưu vào LocalAppData. Có lựa chọn tạo/cập nhật shortcut Desktop; cửa sổ đổi icon sau khi lưu. Taskbar ghim có thể cần bỏ ghim rồi ghim lại. Icon gốc nhúng trong EXE phải build lại khi đổi; muốn thay icon nhúng thì thay `KhoPhimManager/Assets/app.ico` trước khi build.
- Tooltip có nền/chữ tương phản và tự xuống dòng. Nhấn vào poster hoặc tên phim để xem hộp thoại chi tiết; nhấn nút thao tác riêng trên poster không mở hộp thoại.
- Link Hongguo chỉ được tạo từ ID số hợp lệ (giữ ID dưới dạng chuỗi); trái mở trình duyệt, phải sao chép. Không tải video.
- Hộp thoại: poster trái, tên folder, tên Trung, bản dịch tên và mô tả, nguồn mô tả, thông tin số tập/video, thể loại, danh sách phần nếu có dữ liệu rõ ràng. Có nút mở thư mục, mở/sao chép link, sao chép tên/mô tả. Dùng `intro` từ JSON nếu trang không đọc được. Bấm Cập nhật từ Hongguo để lấy mô tả. Trình đọc HTML chỉ hỗ trợ nhãn mô tả `简介` hoặc metadata JSON-LD rõ ràng; nếu HTML động, đổi cấu trúc, HTTP redirect hoặc bị chặn, dùng dữ liệu cũ.
- Số phần: không suy ra từ số tập. Chỉ đọc danh sách mùa `containsSeason` được khai báo rõ ràng trong JSON-LD nếu có. Ngoài ra, hiển thị các thư mục trong kho có tên gốc trùng phần tên cơ sở và hậu tố phần/mùa rõ ràng (ví dụ 第六季, Phần 6); đây là đối chiếu tên, không khẳng định toàn bộ mùa trên Hongguo. Nếu không có dữ liệu trực tuyến rõ ràng, báo chưa xác định tổng số phần. Chưa hỗ trợ xác định phần sắp phát hành một cách đáng tin cậy. Có link khi biết đúng ID; phần có trong kho mở chi tiết và hiện trạng thái thực hiện.
- Tab Dịch thuật: mặc định tắt mạng/tự dịch. Chọn Gemini, OpenAI hoặc API tùy chỉnh tương thích OpenAI, nhập API Key và tên model phù hợp tài khoản (model mặc định là gợi ý có thể đổi). API Key mã hóa bằng DPAPI Windows cho người dùng hiện tại, không lưu plaintext trong settings hoặc gửi lên GitHub. Tự động dịch khi mở phim hoặc nhấn Dịch / dịch lại. Chỉ gửi tên gốc và mô tả, không gửi file video hay đường dẫn. Dịch có thể tính phí. Bản dịch được cache theo cặp tên/mô tả; mô tả online cũng được cache để xem offline. Từ V2.0, tự dịch các phim thiếu bản dịch khi quét kho nếu bật tự dịch. Cần Internet cho truy cập Hongguo/dịch mới, không cần Internet để duyệt kho và xem bản dịch đã lưu. Chưa tích hợp mô hình offline hay Google Cloud Translation.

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
- Thanh trượt 75–270 DIP (75 là dạng danh sách), +/- hoặc Ctrl + cuộn chuột trên danh sách để đổi cỡ poster; ảnh tỷ lệ 2:3, mỗi bộ phim một hàng, cuộn ngang nếu nhiều phần. F11/ESC toàn màn hình, nút ☰ ẩn/hiện sidebar. Khi sidebar ẩn, dùng nút chuyển tab phía trên. F5 quét lại; Ctrl+F tìm theo tên.
- Trước V2.1, Cài đặt cho phép sắp xếp theo tên (thứ tự số tự nhiên như Explorer), ngày sửa đổi, ngày tạo, dung lượng video. Tùy chọn theo Explorer đọc cột sắp xếp đầu tiên của cửa sổ Explorer đang mở đúng đường dẫn, khoảng 3 giây/lần. Hỗ trợ tên/ngày sửa đổi/ngày tạo; nếu không đọc được, dùng lựa chọn thủ công. Không đồng bộ group-by, thứ tự kéo tay, nhiều cột hoặc mọi kiểu view đặc biệt; Windows 11 tab Explorer/ổ mạng có thể không trả dữ liệu COM. Dung lượng video không nhất thiết giống cột Size của Explorer.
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
