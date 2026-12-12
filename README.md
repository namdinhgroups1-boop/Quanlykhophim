# Kho Phim Manager V2.3.1 — sửa lỗi đổi tên và đồng bộ các phần

## Nội dung bản V2.3.1
- Dừng theo dõi thư mục và hủy/đợi lượt quét đang chạy trước khi lập kế hoạch đổi tên. Khóa đọc/ghi chung giữa quét, giải mã ảnh và đổi tên. Việc đổi tên chủ động chạy ở luồng nền, không chặn toàn bộ giao diện Windows; khóa các thao tác thay đổi kho trong lúc giao dịch.
- Thử lại có giới hạn với Access Denied / sharing violation / lock violation (5, 32, 33). Thông báo ghi rõ nguồn, đích, mã lỗi Windows và tình trạng hoàn tác. Không nâng quyền, thay ACL, tự đóng ứng dụng khác hoặc xóa dữ liệu.
- Đã thực hiện ↔ Chưa thực hiện không liên quan đến đổi tên: cập nhật cài đặt ngay, không quét cả kho. Chuyển đến/ra Không thực hiện và các lệnh xếp hàng dùng giao dịch chung. Đổi số/prefix đơn thuần không đụng MP4 trong giao dịch; quét đồng bộ có thể sửa MP4 cũ nếu cần.
- Nếu một thư mục khác bị khóa khi dồn số, và toàn bộ giao dịch đã hoàn tác thành công, thử thực hiện phần người dùng chọn trước. Nếu thành công, lưu số giải phóng và thử dồn lại khi hết khóa; F5 thử lại ngay. Nếu chính thư mục chọn bị khóa, báo lỗi và không giả vờ thành công. Số có thể tạm trống trong trường hợp này. Không tiếp tục tự đổi tên nếu hoàn tác chưa đầy đủ; kiểm tra các tên tạm .kpm-rename- trước khi mở lại.
- Bỏ menu Sửa tên trên tên phim. Tên đã chỉnh trong Windows được bảo vệ theo lịch sử thư mục/ID; tên địa phương đã có khi nâng cấp được ưu tiên. Phim mới có tên Trung vẫn được dịch tự động. Nếu tên thư mục chưa dịch nhưng đã dùng chữ Latin/Vietnamese, hệ thống ưu tiên giữ tên có sẵn khi không rõ lịch sử.
- Chuột phải ảnh bìa → Đồng bộ name. Lấy tên thực tế của phần được chọn, đổi tên các phần liên quan, giữ số hiện tại, đuôi S và tiền tố X (nếu có), không tự đánh số cho phần mới. Đồng bộ file MP4 đơn; với nhiều tập, giữ số/tên tập riêng để tránh đè. Xem trước danh sách rồi OK; không thay nội dung video, Series.json hoặc poster.jpg. Nhận diện theo số và thông tin bộ phim; nếu thiếu metadata hoặc không thể nhận diện an toàn thì không tự gộp theo suy đoán.
- Căn ngôi sao vào giữa khoảng cách thực giữa hai bìa (bao gồm lề phải của bìa trước), giữ kích thước và màu. Bố cục, cache, dịch trước và tải ảnh bất đồng bộ tiếp tục được kế thừa.

## Kiểm tra trên Windows trước khi dùng kho thật
1. Sao lưu kho và `%LOCALAPPDATA%\KhoPhimManager` (settings.json, settings.json.bak và cache). Không chạy hai phiên bản đồng thời.
2. Chạy workflow V2.3.1, xác nhận bước Test library and settings và Build đều xanh. Thử trên bản sao kho phim.
3. Chọn Xếp hàng/Bỏ xếp hàng/xếp lại phim có số trống; thử các nút ở cả ba tab, kiểm tra folder và MP4. Thử phim có phần chưa đánh số, phần đang Không thực hiện.
4. Sửa tên một folder ngoài Explorer, chờ cập nhật hoặc F5. Chuột phải ảnh phần đó → Đồng bộ name, xác nhận số và đuôi S không đổi và tên MP4 đúng. Thoát/mở lại để kiểm tra không bị cache ghi đè.
5. Nếu Windows báo Access Denied cả khi đã thoát ứng dụng, kiểm tra quyền đổi tên và đóng các chương trình đang dùng thư mục. Không xóa tên tạm hoặc dữ liệu để giải quyết lỗi. Gửi thông báo lỗi đầy đủ nếu còn gặp vấn đề.

Bản này đã kiểm tra tĩnh và bổ sung test hồi quy, chưa chạy .NET SDK hoặc WPF Windows tại môi trường tạo gói. GitHub Actions được cấu hình chạy test trước publish.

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
5. Mở lượt chạy. Bước test phải thành công trước khi build. Khi toàn bộ lượt chạy xanh, kéo xuống Artifacts (Tệp tạo tác) → `KhoPhimManager-v2.3.1-Windows-x64`.
6. Giải nén ZIP tải về. GitHub có thể bọc thêm một ZIP bên ngoài: giải nén tiếp `KhoPhimManager-v2.3.1-win-x64.zip`. Chạy `KhoPhimManager.exe` trong thư mục đã giải nén. **Không tách riêng EXE khỏi các DLL cùng thư mục.** Không cần cài .NET hay Python vì gói tự chứa runtime. Đây là bản portable, không phải Setup.exe. Bản chưa ký số; kiểm tra nguồn và không tắt bảo mật Windows.

Nếu build lỗi, mở bước màu đỏ, sao chép phần log lỗi đầu tiên (có tên tệp và số dòng) để sửa chính xác. Không tự thay phiên bản SDK hoặc thư viện hàng loạt.

## Nâng cấp từ V2.0 đang chạy ổn

1. Thoát phiên bản đang mở. Mở Win+R, nhập `%LOCALAPPDATA%\KhoPhimManager`, sao lưu toàn bộ thư mục này ra nơi khác (đặc biệt settings.json và settings.json.bak). Không xóa dữ liệu kho phim.
2. Trong repo `Quanlykhophim` hiện tại, tải đè toàn bộ nội dung thư mục `KhoPhimManager`, `Tests`, `README.md`, `KIEM-TRA.txt` từ ZIP v2.3.1, đúng cấp thư mục. Các file C# mới và thư mục `Assets` phải có đầy đủ. Giữ nguyên `.gitignore` cũ hoặc bỏ qua nếu không có.
3. Mở `.github/workflows/build.yml` đang có trên repo, nhấn Edit, dán nội dung file workflow v2.3.1 trong ZIP (hoặc bản tải riêng), commit. Nếu workflow chưa tồn tại thì tạo theo bước 3 ở trên.
4. Chạy Actions trên commit mới nhất (không Re-run jobs của commit cũ). Khi thành công tải artifact v2.3.1; giải nén vào thư mục MỚI, không ghi đè bản đang chạy. Chạy v2.3.1. Ứng dụng dùng cùng LocalAppData và cùng định danh phim như V2.0. Không chạy hai bản đồng thời. Nếu muốn quay về bản cũ, đóng v2.3 rồi phục hồi bản sao lưu cài đặt nếu cần.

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
