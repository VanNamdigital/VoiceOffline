# Voice Offline 2.0

Đọc tiếng Anh offline trên Windows bằng các giọng có sẵn như Microsoft Zira / David. Không cần tài khoản, mạng, NuGet hoặc dịch vụ bên ngoài.

## Dùng hằng ngày

- **Bôi đen → Ctrl+C** hoặc Copy: tự đọc khi **● Tự đọc** có màu xanh. Copy bằng menu chuột phải hoặc nút Copy trong ChatGPT cũng được.
- **▶ Đọc**: đọc clipboard, kể cả khi tự đọc đang tắt. Nút này chuyển thành **Ⅱ** khi đang đọc và **▷** khi tạm dừng.
- **Ⅱ / ▷**: bấm cùng nút đó để tạm dừng / nghe tiếp tại vị trí đang đọc. Muốn đọc lại từ đầu khi đang nghe, chuột phải → **Đọc lại clipboard**.
- **■ Dừng**: hủy cả âm thanh lẫn lượt đọc đang chờ. Copy đoạn mới để bắt đầu lượt tiếp theo.
- **● Tự đọc**: bật / tắt. Khi tắt, phần mềm dừng đọc; bật lại không tự đọc clipboard cũ.
- **⚙**: chọn giọng tiếng Anh, tốc độ, âm lượng; nghe thử hoặc khôi phục mặc định.
- Kéo **⋮** để di chuyển. Thanh ghi nhớ vị trí và tự trở lại vùng màn hình nếu màn hình phụ bị ngắt.
- Chuột phải thanh nổi → **Ẩn thanh đọc**. Chuột phải biểu tượng loa ở khay hệ thống → **Hiện thanh đọc**. Bấm trái biểu tượng loa vẫn bật / tắt tự đọc như bản trước.
- **Space** tạm dừng / tiếp tục, **Esc** dừng, khi thanh đọc đang có tiêu điểm. Không đăng ký phím tắt toàn hệ thống.

Thanh nổi chỉ **60 × 18** ở mức hiển thị Windows 100%, bằng một nửa chiều rộng và chiều cao của bản 120 × 36. Các nút dùng biểu tượng **▶ (đổi thành Ⅱ / ▷ khi đọc) / ■ / ● / ⚙**. Di chuột lên nút để xem tên và thao tác. Thanh tiến độ mảnh bên dưới thể hiện vị trí ký tự trong đoạn đọc, không phải thời gian còn lại. Các tùy chọn đầy đủ nằm trong menu chuột phải và cửa sổ ⚙.

## Những điểm đã cải thiện

- Có tạm dừng / tiếp tục, tiến độ, âm lượng và trạng thái qua chú thích khi di chuột.
- Copy liên tiếp được gom trong khoảng 180 ms. Đoạn mới thay thế đoạn cũ, kể cả khi đang tạm dừng; không xếp hàng hàng loạt đoạn không còn cần nghe.
- **Bỏ ký hiệu Markdown khi đọc** mặc định bật: bỏ dấu tiêu đề, danh sách, chữ đậm, dấu code và URL trong liên kết Markdown; giữ nội dung để đọc. Có thể tắt nếu cần đọc nguyên văn.
- **Mặc định** đưa giọng về Zira (hoặc giọng tiếng Anh đầu tiên còn có), tốc độ −1, âm lượng 100%, bật xử lý Markdown. Không thay đổi trạng thái tự đọc.
- Tốc độ và âm lượng áp dụng ngay; giọng mới áp dụng từ lượt đọc tiếp theo.
- Cài đặt được lưu bằng thay thế tệp an toàn và có bản dự phòng. Một giá trị bị lỗi không làm mất các tùy chọn khác.
- Trình cài đặt luôn biên dịch mã nguồn mới, kiểm tra tệp trước khi thay thế và giữ bản ứng dụng trước đó.

## Phạm vi và dữ liệu

Ứng dụng chỉ đọc **văn bản trong clipboard**, không đọc chữ trong hình ảnh. Ảnh, tệp và văn bản rỗng được bỏ qua khi tự đọc. Không đọc clipboard cũ khi mới khởi động. Đoạn trên 100.000 ký tự được từ chối với thông báo để bạn copy từng phần; ứng dụng không âm thầm cắt nội dung.

Trong sử dụng thông thường, ứng dụng không thay đổi clipboard, không gửi dữ liệu ra mạng, không lưu nội dung đã đọc hoặc âm thanh ra đĩa. Văn bản chỉ nằm tạm trong bộ nhớ khi đang đọc. Chất lượng phát âm phụ thuộc giọng tiếng Anh Windows đã cài; bản nâng cấp này không thay thế mô hình giọng nói.

## Cài đặt / cập nhật

Chạy `install.ps1` bằng PowerShell để cài vào `%LOCALAPPDATA%\Programs\VoiceOffline\VoiceOffline.exe`, tạo hoặc cập nhật shortcut Desktop, Start menu và Startup. Không cần quyền quản trị. Ứng dụng tự chạy khi đăng nhập Windows.

Khi cập nhật, giọng, tốc độ, âm lượng, trạng thái tự đọc và vị trí hiện có được giữ lại. Cài đặt nằm ở `%LOCALAPPDATA%\VoiceOffline\settings.xml`; bản dự phòng là `settings.xml.bak`.

Bản thực thi cũ được giữ tại `%LOCALAPPDATA%\Programs\VoiceOffline\VoiceOffline.previous.exe`. Nếu cần quay lại, thoát ứng dụng rồi thay `VoiceOffline.exe` bằng bản này để các shortcut tiếp tục trỏ đúng.

Chạy `uninstall.ps1` để gỡ ứng dụng, bản thực thi dự phòng và các shortcut. Cài đặt cá nhân được giữ lại.

## Biên dịch và kiểm tra

- `build.ps1`: dùng C# compiler và .NET Framework có sẵn trong Windows, tạo `bin\VoiceOffline.exe`.
- `bin\VoiceOffline.exe --self-test <thư mục>`: tạo WAV bằng từng giọng tiếng Anh đã cài để kiểm tra offline, không phát loa.
- `test.ps1`: biên dịch rồi kiểm tra tích hợp trên Windows, gồm clipboard, đọc / dừng, tạm dừng / tiếp tục, thay đoạn đang tạm dừng, copy liên tiếp, giới hạn độ dài, làm sạch Markdown, điều chỉnh tốc độ / âm lượng, khôi phục cài đặt, vị trí màn hình và thoát ứng dụng.

Kiểm tra tích hợp dùng clipboard thật: tạm đóng bản đã cài nếu đang chạy, lưu clipboard, chạy kiểm tra, khôi phục clipboard và mở lại bản đã cài. Tránh copy trong lúc kiểm tra; nếu phát hiện clipboard bị đổi từ bên ngoài, bộ kiểm tra dừng để giữ nội dung mới. Các bản chạy thử có cửa sổ và cấu hình riêng. Báo cáo, WAV và ảnh giao diện nằm trong `test-results\integration-...`; ảnh được vẽ trực tiếp từ cửa sổ ứng dụng, không chụp nội dung màn hình khác.

Tham khảo API: [System.Speech.Synthesis — Microsoft Learn](https://learn.microsoft.com/en-us/dotnet/api/system.speech.synthesis.speechsynthesizer).
