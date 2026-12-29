using System;
using System.Collections.Generic;

namespace BadmintonChatbot
{
    public static class DefaultSeed
    {
        public static Lesson CreateDefaultLesson()
        {
            string now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            Lesson lesson = new Lesson();
            lesson.id = "badminton-10-backhand-serve";
            lesson.title = "Kĩ thuật giao cầu trái tay (Giáo dục thể chất 10)";
            lesson.subject = "Giáo dục thể chất 10 — Nội dung tự chọn: Cầu lông";
            lesson.summary = "Kĩ thuật giao cầu trái tay (trọng tâm ở lớp 10 là giao cầu thấp gần trái tay) giúp người chơi khởi đầu pha cầu chính xác, quỹ đạo thấp sát mép lưới và dễ chuyển sang tư thế phòng thủ hoặc bắt lưới chủ động.";
            lesson.isActive = true;
            lesson.isDefault = true;
            lesson.createdAt = now;
            lesson.updatedAt = now;

            lesson.sections = new List<LessonSection>();

            LessonSection sec11 = new LessonSection();
            sec11.id = "sec-1-1";
            sec11.code = "1.1";
            sec11.title = "Khái niệm và giá trị chiến thuật";
            sec11.content = "Giao cầu trái tay là kĩ thuật dùng mặt vợt trái tay đẩy nhẹ quả cầu từ trước thân người sang ô giao cầu chéo của đối phương. Nhờ biên độ vung vợt ngắn và lực kiểm soát tinh tế từ ngón cái, cầu bay vòng cung thấp sát mép trên lưới và rơi gần đường giao cầu gần. Kĩ thuật này là lựa chọn bắt buộc trong đánh đôi để hạn chế đối phương tấn công sớm, đồng thời rất phổ biến trong đánh đơn hiện đại.";
            sec11.keyPoints = new List<string>
            {
                "Dùng mặt vợt trái tay đẩy nhẹ quả cầu từ trước thân người sang ô giao cầu chéo của đối phương.",
                "Biên độ vung vợt ngắn, lực kiểm soát tinh tế từ ngón cái giúp cầu bay vòng cung thấp sát mép trên lưới và rơi gần đường giao cầu gần.",
                "Là lựa chọn bắt buộc trong đánh đôi để hạn chế đối phương tấn công sớm và rất phổ biến trong đánh đơn hiện đại."
            };
            lesson.sections.Add(sec11);

            LessonSection sec12 = new LessonSection();
            sec12.id = "sec-1-2";
            sec12.code = "1.2";
            sec12.title = "Các giai đoạn thực hiện kĩ thuật (Quy ước chung)";
            sec12.content = "Lưu ý: Mô tả dưới đây quy ước cho người thuận tay phải; học sinh thuận tay trái đổi bên tương ứng. Kĩ thuật gồm 4 giai đoạn: (1) Cách cầm vợt và cầm cầu, (2) Tư thế chuẩn bị (TTCB), (3) Thực hiện kĩ thuật (Đánh cầu), (4) Kết thúc động tác.";
            sec12.keyPoints = new List<string>
            {
                "Lưu ý: Mô tả dưới đây quy ước cho người thuận tay phải; học sinh thuận tay trái đổi bên tương ứng.",
                "Học sinh thuận tay trái: tay trái cầm vợt kiểu trái tay, chân trái đứng trước chịu trọng lượng chính (~70%), chân phải đứng sau kiễng gót, tay phải cầm cầu."
            };
            lesson.sections.Add(sec12);

            LessonSection sec121 = new LessonSection();
            sec121.id = "sec-1-2-1";
            sec121.code = "1.2.1";
            sec121.title = "Cách cầm vợt và cầm cầu";
            sec121.content = "Cầm vợt kiểu trái tay: Hướng đầu vợt sang trái và hơi lên trên; đặt đệm ngón tay cái tì dọc lên mặt phẳng rộng phía trong cán vợt làm điểm tựa phát lực, ngón trỏ ôm vòng qua mặt ngoài, ba ngón còn lại nắm tự nhiên. Nên cầm hơi cao lên phía trên cán vợt để tăng cảm giác cầu và độ linh hoạt cổ tay. Cầm cầu: Dùng đầu ngón cái và ngón trỏ tay trái kẹp nhẹ vào đầu 1–2 cánh lông cầu (đế cầu chúc xuống, hướng về phía mặt vợt) để khi thả cầu không bị vướng tay.";
            sec121.keyPoints = new List<string>
            {
                "Cầm vợt trái tay: đệm ngón cái tì dọc mặt phẳng rộng phía trong cán vợt làm điểm tựa phát lực, ngón trỏ ôm mặt ngoài, ba ngón còn lại nắm tự nhiên.",
                "Nên cầm hơi cao lên phía trên cán vợt (gần cổ cán vợt) để tăng cảm giác cầu và độ linh hoạt cổ tay.",
                "Cầm cầu: dùng đầu ngón cái và ngón trỏ tay trái kẹp nhẹ vào đầu 1–2 cánh lông cầu, đế cầu chúc xuống hướng về phía mặt vợt."
            };
            lesson.sections.Add(sec121);

            LessonSection sec122 = new LessonSection();
            sec122.id = "sec-1-2-2";
            sec122.code = "1.2.2";
            sec122.title = "Tư thế chuẩn bị (TTCB)";
            sec122.content = "Vị trí đứng và chân: Đứng sau đường giới hạn giao cầu gần 0,5–1 m (không chạm vạch). Chân phải (cùng bên tay cầm vợt) đứng trước, trọng lượng cơ thể dồn nhiều lên chân trước (~70%); chân trái đứng sau và kiễng gót để giữ thăng bằng. Tư thế tay: Tay trái cầm cầu đưa ra trước thân người ngang thắt lưng/hông; tay phải cầm vợt nâng khuỷu tay tự nhiên, đầu vợt chếch xuống dưới, mặt vợt đặt ngay phía sau quả cầu.";
            sec122.keyPoints = new List<string>
            {
                "Đứng sau đường giới hạn giao cầu gần 0,5–1 m (không chạm vạch).",
                "Chân phải (cùng bên tay cầm vợt) đứng trước, trọng lượng dồn nhiều lên chân trước (~70%); chân trái đứng sau kiễng gót giữ thăng bằng.",
                "Tay trái cầm cầu đưa ra trước thân người ngang thắt lưng/hông; tay phải nâng khuỷu tay tự nhiên, đầu vợt chếch xuống dưới, mặt vợt đặt ngay sau quả cầu."
            };
            lesson.sections.Add(sec122);

            LessonSection sec123 = new LessonSection();
            sec123.id = "sec-1-2-3";
            sec123.code = "1.2.3";
            sec123.title = "Thực hiện kĩ thuật (Đánh cầu)";
            sec123.content = "Chuyển động đánh cầu: Từ TTCB, tay phải đưa nhẹ vợt ra sau lấy đà ngắn rồi nhanh chóng đẩy vợt từ sau ra trước, đồng thời tay trái thả cầu để mặt vợt tiếp xúc vào phần đế cầu. Điểm tiếp xúc và phát lực: Mặt vợt khi tiếp xúc cầu không cao quá thắt lưng (dưới 1,15 m theo luật hiện hành). Dùng lực đẩy nhẹ của ngón cái kết hợp cẳng tay kéo theo cổ tay cắt đẩy ngang ra trước với lực vừa phải để cầu bay vòng cung sát mép lưới và rơi gần đường giao cầu gần bên ô đối diện.";
            sec123.keyPoints = new List<string>
            {
                "Đưa nhẹ vợt ra sau lấy đà ngắn rồi đẩy vợt liên tục từ sau ra trước, đồng thời tay trái thả cầu để mặt vợt chạm phần đế cầu.",
                "Điểm tiếp xúc không cao quá thắt lưng (toàn bộ quả cầu dưới 1,15 m theo luật BWF hiện hành).",
                "Dùng lực đẩy nhẹ của ngón cái kết hợp cẳng tay và cổ tay cắt đẩy ngang ra trước với lực vừa phải."
            };
            lesson.sections.Add(sec123);

            LessonSection sec124 = new LessonSection();
            sec124.id = "sec-1-2-4";
            sec124.code = "1.2.4";
            sec124.title = "Kết thúc động tác";
            sec124.content = "Sau khi cầu rời mặt vợt, dừng vợt gọn ở phía trước thân người (không vung vợt quá cao), sau đó nhanh chóng thu vợt về ngang ngực ở tư thế chuẩn bị cơ bản, mắt quan sát đối thủ để sẵn sàng đánh trả quả cầu tiếp theo.";
            sec124.keyPoints = new List<string>
            {
                "Dừng vợt gọn ở phía trước thân người sau khi cầu rời mặt vợt (không vung vợt quá cao).",
                "Nhanh chóng thu vợt về ngang ngực ở tư thế chuẩn bị cơ bản, mắt quan sát đối thủ để sẵn sàng đánh trả."
            };
            lesson.sections.Add(sec124);

            LessonSection sec14 = new LessonSection();
            sec14.id = "sec-1-4";
            sec14.code = "1.4";
            sec14.title = "Luật giao cầu và phạm vi sân cần nắm vững";
            sec14.content = "Vị trí đứng và hướng giao: Giao cầu chéo sân từ ô phải khi điểm số chẵn (0, 2, 4...) và từ ô trái khi điểm số lẻ (1, 3, 5...). Quy định về chân: Cả hai chân người giao phải tiếp xúc cố định với mặt sân từ lúc bắt đầu động tác đến khi cầu rời mặt vợt; không giẫm vạch, không nhấc hẳn bàn chân hoặc kéo lê chân. Chiều cao tiếp xúc cầu: Theo sách giáo khoa phổ thông, mặt vợt tiếp xúc cầu không cao quá thắt lưng (dưới xương sườn cuối cùng). Theo luật BWF hiện hành, toàn bộ quả cầu tại thời điểm tiếp xúc phải ở dưới mức 1,15 m tính từ mặt sân. Mặt vợt và chuyển động: Đầu vợt phải hướng chếch xuống dưới thấp hơn tay cầm; phải đánh vào phần đế cầu trước; chuyển động đưa vợt ra trước phải liên tục, không dừng khựng giữa chừng hay làm động tác giả (nhử cầu). Giới hạn ô giao cầu: Đường giao cầu gần cách lưới 1,98 m. Khi đánh đơn dùng biên dọc trong (rộng 5,18 m) và biên ngang cuối sân; khi đánh đôi dùng biên dọc ngoài (rộng 6,1 m) nhưng đường giao cầu xa lùi vào 0,76 m so với biên ngang cuối sân.";
            sec14.keyPoints = new List<string>
            {
                "Giao cầu chéo sân: ô phải khi điểm chẵn (0, 2, 4...), ô trái khi điểm lẻ (1, 3, 5...).",
                "Cả hai chân tiếp xúc cố định với mặt sân cho đến khi cầu rời mặt vợt; không giẫm vạch, không nhấc hẳn bàn chân hay kéo lê chân (kiễng gót vẫn hợp lệ nếu mũi chân chạm sân cố định).",
                "Chiều cao tiếp xúc cầu: dưới thắt lưng / dưới xương sườn cuối (SGK) hoặc toàn bộ quả cầu dưới 1,15 m tính từ mặt sân (luật BWF hiện hành).",
                "Đầu vợt hướng chếch xuống thấp hơn tay cầm, chạm đế cầu trước, động tác liên tục không khựng hay nhử cầu.",
                "Giới hạn sân: đường giao cầu gần cách lưới 1,98 m; đánh đơn rộng 5,18 m đến biên ngang cuối sân; đánh đôi rộng 6,1 m nhưng đường giao cầu xa lùi vào 0,76 m so với biên ngang cuối sân."
            };
            lesson.sections.Add(sec14);

            lesson.comparisons = new List<LessonComparisonRow>();
            lesson.comparisons.Add(CreateComparison(
                "Vị trí chân (tay phải)",
                "Giao cầu trái tay",
                "Chân phải trước, chân trái sau kiễng gót; trọng tâm dồn chân trước.",
                "Giao cầu thuận tay",
                "Chân trái trước, chân phải sau xoay ngang; trọng tâm dồn chân sau rồi chuyển lên chân trước."
            ));
            lesson.comparisons.Add(CreateComparison(
                "Đường vung vợt",
                "Giao cầu trái tay",
                "Ngắn, đẩy vợt từ sau ra trước ở phía trước thân người.",
                "Giao cầu thuận tay",
                "Rộng, vung vợt từ trên xuống dưới, ra trước ở bên phải thân người."
            ));
            lesson.comparisons.Add(CreateComparison(
                "Lực chủ đạo",
                "Giao cầu trái tay",
                "Lực đẩy của ngón cái kết hợp cẳng tay và cổ tay vừa phải.",
                "Giao cầu thuận tay",
                "Lực chuyển trọng tâm kết hợp tăng lực gập cổ tay."
            ));
            lesson.comparisons.Add(CreateComparison(
                "Kết thúc vợt",
                "Giao cầu trái tay",
                "Dừng gọn ở phía trước rồi thu tay về TTCB.",
                "Giao cầu thuận tay",
                "Dừng vợt bên trái trên cao rồi trở về TTCB."
            ));

            lesson.commonErrors = new List<LessonErrorRow>();
            lesson.commonErrors.Add(CreateError(
                "Cầu bay quá cao hoặc rúc lưới",
                "Độ nghiêng mặt vợt khi tiếp xúc chưa đúng; lực cổ tay chưa đều.",
                "Lặp lại động tác mô phỏng không cầu để cố định góc mặt vợt; tập đẩy cầu nhẹ từ cự ly gần."
            ));
            lesson.commonErrors.Add(CreateError(
                "Đánh trượt hoặc trúng lông cầu",
                "Thả cầu quá sớm/quá muộn; cầm cầu lệch hướng.",
                "Kẹp nhẹ đầu 1–2 cánh lông sao cho đế cầu hướng thẳng mặt vợt; phối hợp nhịp buông tay và đẩy vợt."
            ));
            lesson.commonErrors.Add(CreateError(
                "Phạm luật chiều cao hoặc đầu vợt",
                "Đưa tay cầm cầu lên ngang ngực; cổ tay bẻ ngược làm đầu vợt ngang tay cầm.",
                "Hạ thấp tay cầm cầu xuống ngang hông (dưới 1,15 m); giữ khuỷu tay cao tự nhiên để đầu vợt luôn chúc xuống."
            ));
            lesson.commonErrors.Add(CreateError(
                "Phạm luật chân hoặc nhử cầu",
                "Nhấc hẳn chân, giẫm vạch hoặc khựng vợt giữa chừng để nhìn đối thủ.",
                "Đứng lùi sau vạch 0,5–1 m; giữ cố định mũi bàn chân sau và thực hiện một nhịp đẩy dứt khoát."
            ));

            lesson.faqs = new List<LessonFaq>();
            lesson.faqs.Add(CreateFaq(
                "faq-1",
                "2.1. Tư thế và thao tác kĩ thuật",
                "Tại sao giao cầu thuận tay đứng chân trái trước, còn giao cầu trái tay lại đứng chân phải trước?",
                "Khi giao trái tay bằng tay phải, đặt chân phải lên trước giúp mở không gian phía trước hông, giữ trục vai – tay phải ổn định và gần lưới hơn; đồng thời ngay khi cầu đi, người chơi dễ dồn trụ hoặc bước lên bắt lưới nếu đối phương bỏ nhỏ.",
                new List<string> { "chân trái trước", "chân phải trước", "thuận tay", "trái tay", "tại sao", "tư thế đứng", "bắt lưới" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-2",
                "2.1. Tư thế và thao tác kĩ thuật",
                "Em thuận tay trái thì phải đứng chân nào và cầm vợt ra sao?",
                "Thực hiện đối xứng ngược lại hoàn toàn: tay trái cầm vợt kiểu trái tay, chân trái đặt trước chịu trọng lượng chính (~70%), chân phải đứng sau kiễng gót, tay phải cầm cầu.",
                new List<string> { "thuận tay trái", "tay trái", "đứng chân nào", "đối xứng", "cầm vợt" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-3",
                "2.1. Tư thế và thao tác kĩ thuật",
                "Có phải thả cho cầu rơi tự do một đoạn rồi mới đánh không, hay vừa mở tay là đánh luôn?",
                "Không tung cầu lên và không thả rơi quá xa làm lệch nhịp. Chỉ đưa cầu ra ngay trước mặt vợt, mở nhẹ hai ngón tay thả cầu đúng khoảnh khắc mặt vợt đẩy tới chạm đế cầu (tránh đánh khi cầu còn kẹp chặt trong tay để không đánh vào tay và không phạm luật).",
                new List<string> { "thả cầu", "rơi tự do", "mở tay", "đánh luôn", "tung cầu", "nhịp thả" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-4",
                "2.1. Tư thế và thao tác kĩ thuật",
                "Cầm sát cuối cán vợt giống khi đập cầu có được không?",
                "Không sai luật nhưng khó kiểm soát lực. Khi giao trái tay nên dịch tay cầm lên cao hơn một chút (gần cổ cán vợt) để giảm độ nặng đầu vợt, giúp điều chỉnh góc mặt vợt và lực đẩy chính xác hơn.",
                new List<string> { "cuối cán vợt", "cầm vợt cao", "cổ cán vợt", "giống khi đập cầu", "kiểm soát lực" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-5",
                "2.1. Tư thế và thao tác kĩ thuật",
                "Em hay đánh trúng vào ngón tay cầm cầu hoặc cầu bay lệch sang một bên, vì sao?",
                "Thường do cầm sâu vào thân hoặc đế cầu khiến ngón tay che mất điểm tiếp xúc, hoặc vung vợt vòng ngang từ phải sang trái thay vì đẩy thẳng về ô chéo. Chỉ cần kẹp rất nhẹ vào đầu 1–2 cánh lông và đẩy thẳng mặt vợt theo hướng mục tiêu.",
                new List<string> { "trúng ngón tay", "đánh vào tay", "lệch sang một bên", "cầm cầu", "bay lệch", "1-2 cánh lông" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-6",
                "2.2. Luật thi đấu",
                "Sách giáo khoa ghi không cao quá thắt lưng, nhưng trên truyền hình VĐV giao gần ngang ngực, vậy theo quy định nào?",
                "Luật BWF hiện hành quy định mốc cố định 1,15 m tính từ mặt sân thay cho mốc dưới xương sườn cuối trước đây để đảm bảo công bằng chiều cao. Với người cao 1,90 m, mốc 1,15 m nằm dưới eo; nhưng với người cao 1,55–1,60 m, mốc 1,15 m có thể gần ngang ngực. Trong giờ học không có thước đo quang học, quy tắc dưới thắt lưng trong sách giáo khoa là chuẩn trực quan, dễ áp dụng nhất.",
                new List<string> { "1,15 m", "1.15 m", "thắt lưng", "ngang ngực", "xương sườn", "bwf", "chiều cao" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-7",
                "2.2. Luật thi đấu",
                "Chân sau kiễng gót như sách giáo khoa hướng dẫn có bị tính là lỗi nhấc chân không?",
                "Không. Luật chỉ yêu cầu một phần của cả hai bàn chân tiếp xúc cố định với mặt sân từ lúc bắt đầu đến khi đánh cầu. Kiễng gót nhưng mũi bàn chân sau vẫn chạm sân cố định là hoàn toàn hợp lệ; chỉ phạm lỗi khi nhấc rời hẳn cả bàn chân hoặc kéo lê mũi chân trước khi cầu rời vợt.",
                new List<string> { "kiễng gót", "nhấc chân", "lỗi chân", "mũi bàn chân", "chạm sân", "kéo lê" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-8",
                "2.2. Luật thi đấu",
                "Giao cầu chạm mép trên lưới rồi vẫn rơi vào đúng ô giao cầu đối phương thì có phải giao lại (Let) không?",
                "Không giao lại. Khác với bóng bàn hay quần vợt, trong cầu lông quả giao cầu chạm mép lưới nhưng vẫn đi qua và rơi đúng ô giao cầu hợp lệ thì pha cầu tiếp tục bình thường.",
                new List<string> { "chạm mép trên lưới", "chạm lưới", "let", "giao lại", "đúng ô", "mép lưới" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-9",
                "2.2. Luật thi đấu",
                "Nếu đang giao mà lỡ đánh trượt hoàn toàn không chạm cầu thì có được giao lại không?",
                "Không. Khi vợt đã bắt đầu chuyển động liên tục về phía trước để giao cầu mà người giao đánh hụt thì vẫn bị tính là phạm lỗi giao cầu và mất điểm.",
                new List<string> { "đánh trượt", "đánh hụt", "không chạm cầu", "giao lại", "mất điểm", "phạm lỗi" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-10",
                "2.2. Luật thi đấu",
                "Đang giữ tư thế giao cầu trái tay nhưng bất ngờ búng cổ tay hất bổng cầu ra cuối sân có phạm luật không?",
                "Hợp lệ, miễn là lúc chạm cầu vẫn đảm bảo chiều cao dưới quy định (dưới thắt lưng / 1,15 m), đầu vợt chúc xuống và không khựng hoặc nhử vợt trước khi đánh. Đây là biến thể giao cầu nhanh/bổng trái tay (flick serve) dùng để gây bất ngờ khi đối thủ đứng quá sát vạch.",
                new List<string> { "búng cổ tay", "hất bổng", "cuối sân", "flick serve", "giao cầu nhanh", "bất ngờ" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-11",
                "2.3. Chiến thuật và ứng dụng thực tế",
                "Đánh đơn có được dùng giao cầu trái tay không, hay bắt buộc phải giao thuận tay cao sâu?",
                "Luật không bắt buộc kiểu giao cầu. Trong đánh đơn vẫn hoàn toàn được dùng giao cầu trái tay; hiện nay nhiều vận động viên đánh đơn ưu tiên giao cầu thấp gần trái tay để tránh bị đối thủ đập cầu ngay từ quả trả giao.",
                new List<string> { "đánh đơn", "thuận tay cao sâu", "giao cầu trái tay", "có được dùng", "bắt buộc" }
            ));
            lesson.faqs.Add(CreateFaq(
                "faq-12",
                "2.3. Chiến thuật và ứng dụng thực tế",
                "Vì sao em giao cầu trái tay rất hay bị đối thủ lao lên vồ hoặc đập ngay trên lưới?",
                "Nguyên nhân chủ yếu là cầu bay quá cao so với mép lưới (sai độ nghiêng mặt vợt hoặc lực quá mạnh) hoặc rơi quá xa vạch giao cầu gần. Cần chỉnh mặt vợt ít ngửa hơn để cầu đi sát mép lưới, nhắm vào góc chữ T (giữa sân) và xen kẽ giao nhanh ra cuối sân để đối thủ không dám đứng quá sát lưới.",
                new List<string> { "vồ", "đập ngay trên lưới", "bị đập", "chữ t", "giữa sân", "quá cao", "mép lưới" }
            ));

            return lesson;
        }

        private static LessonComparisonRow CreateComparison(
            string criterion,
            string leftLabel,
            string leftValue,
            string rightLabel,
            string rightValue)
        {
            LessonComparisonRow row = new LessonComparisonRow();
            row.criterion = criterion;
            row.leftLabel = leftLabel;
            row.leftValue = leftValue;
            row.rightLabel = rightLabel;
            row.rightValue = rightValue;
            return row;
        }

        private static LessonErrorRow CreateError(string error, string cause, string fix)
        {
            LessonErrorRow row = new LessonErrorRow();
            row.error = error;
            row.cause = cause;
            row.fix = fix;
            return row;
        }

        private static LessonFaq CreateFaq(
            string id,
            string category,
            string question,
            string answer,
            List<string> keywords)
        {
            LessonFaq faq = new LessonFaq();
            faq.id = id;
            faq.category = category;
            faq.question = question;
            faq.answer = answer;
            faq.keywords = keywords ?? new List<string>();
            return faq;
        }
    }
}
