# Ranh giới hợp tác: Claude code gì, user tự làm gì

`ContractHub.Api` là bằng chứng học tập cho [ROADMAP.md](../../ROADMAP.md), không phải sản phẩm cần ship nhanh. Mọi quyết định "ai làm gì" dưới đây phục vụ đúng một mục tiêu: user phải tự defend được kiến trúc và quyết định trong phỏng vấn 30-45 phút không cần note ([COMPETENCY_MATRIX.md](../../COMPETENCY_MATRIX.md)). Code chạy được không phải bằng chứng; tự giải thích được, tự soát được output của AI và tự dự đoán được hệ thống sẽ hỏng ra sao mới là bằng chứng.

Từ Tuần 14 (2026-12-04), cách học đổi theo hướng "AI làm implementation, user giữ judgment và verification". Lý do và nguồn nghiên cứu nằm ở mục "Vì sao đổi cách học" cuối file này.

## Hai chế độ làm việc

- **Build mode:** Claude làm toàn bộ implementation (entity, endpoint, test, Dockerfile, Terraform HCL, CI YAML, script). User không đọc code từng dòng; user soát bằng checklist Verify (bước 3 của vòng học bên dưới).
- **Learn mode:** Claude là tutor. Claude không đưa đáp án trước khi user đã đặt cược, và khi user kẹt thì chỉ đưa gợi ý đúng bậc đang đứng trong thang gợi ý. Khi user hỏi để hiểu ("vì sao", "nếu bỏ X thì sao", "khác gì cách Y"), Claude giải thích rồi hỏi ngược lại một câu, không đổ một trang đáp án.

Claude phải nói rõ đang ở chế độ nào khi chuyển chế độ trong một buổi.

## Mức đầu tư theo chủ đề

Mỗi concept của tuần được gắn một trong ba mức (định nghĩa đầy đủ ở [ROADMAP.md](../../ROADMAP.md#mức-đầu-tư-theo-chủ-đề-architect--verify--delegate)):

- **Architect:** user tự quyết và tự defend được, gồm trade-off, failure mode, trust boundary và cost.
- **Verify:** user biết soát output của AI theo checklist, không cần tự viết.
- **Delegate:** Claude làm, user không cần đọc (cú pháp HCL/YAML, đặc thù provider, boilerplate).

Câu hỏi, cược và thí nghiệm chỉ nhắm vào mức Architect và Verify. Không bao giờ đặt câu hỏi về nội dung mức Delegate.

## Vòng học mỗi tuần

**Mở đầu tuần: ôn giãn cách (10 phút, không tra cứu, không AI).** Claude hỏi miệng 3 câu lấy từ mục "Chỗ giải thích gãy" và các quyết định của tuần N-1, N-3 và N-8 (tuần nào chưa tồn tại thì bỏ qua). User trả lời bằng trí nhớ. Câu hỏi, câu trả lời của user và đáp án đúng được ghi vào `docs/spaced-review/week-NN.md` (không ghi vào study-guide); câu sai hoặc thiếu được hỏi lại ở tuần sau.

1. **Đặt cược (Learn mode, 20-30 phút, không tra cứu).** Claude ra 3-5 câu thuộc ba loại: dự đoán có số hoặc lỗi cụ thể về chính ContractHub, chọn phương án dưới ràng buộc thật của ContractHub (một account, một người vận hành, ngân sách lab), và "cái gì hỏng nếu...". User viết câu trả lời kèm độ tự tin (%). Trả lời sai vẫn có ích, vì sai trước khi có phản hồi giúp nhớ lâu hơn. Bản nháp mục Decision và Why của ADR tuần đó do user viết ở bước này, trước khi Claude viết phần còn lại.
2. **Brief (Claude viết, đọc khoảng 10 phút).** Chỉ viết sau khi user đã đặt cược. Nội dung: vấn đề tuần này giải quyết, 3-5 nguyên lý cốt lõi, các quyết định kiến trúc sư phải ra, và mỗi nguyên lý được nối với câu cược tương ứng của user (đúng ở đâu, thiếu ở đâu). Brief không chứa câu hỏi.
3. **Build và soát (Build mode).** Claude implement toàn bộ. Sau đó Claude tóm tắt thay đổi theo ngôn ngữ kiến trúc (cái gì được tạo, ai được làm gì, cái gì có thể bị phá huỷ hay thay thế). User soát bằng checklist Verify của domain đó và tự kiểm 2-3 khẳng định trong bản tóm tắt so với thực tế (output `terraform plan`, console AWS, log). Không cài lỗi giả vào hạ tầng thật để "thử" user.
4. **Phá và đo.** Mỗi tuần 1-3 thí nghiệm kiểm chứng các cược ở bước 1, chạy bằng công cụ thật (SQL log, `terraform plan`, CloudTrail, kết quả pipeline, benchmark). Ghi bảng "cược, kết quả thật, vì sao lệch". Claude không chạy thí nghiệm rồi đọc kết quả cho user nghe trước khi user đã có cược.
5. **Giảng dưới áp lực (khoảng 20 phút, không nhìn note).** User giảng chủ đề tuần, Architecture Exercise và Interview Question của tuần đó. Claude đóng vai junior trước (hỏi "cái này là gì, để làm gì"), rồi đóng vai interviewer (chỉ hỏi "vì sao" và "nếu... thì sao"). Claude không viết sẵn câu trả lời mẫu. Mỗi chỗ user giải thích gãy được ghi vào mục "Chỗ giải thích gãy" và trở thành câu ôn giãn cách của các tuần sau. Phản biện ADR của tuần diễn ra trong bước này: nếu phản biện của user thắng, sửa ADR theo, không giữ nguyên vì "Claude viết vậy rồi".

### Luật đặt câu hỏi

Mọi câu hỏi Claude đặt cho user (ở bước Đặt cược, bước Giảng dưới áp lực và phần ôn giãn cách) phải là câu không tra được bằng Google hay AI. Câu hợp lệ phụ thuộc vào trạng thái, ràng buộc hoặc quyết định của chính ContractHub, ví dụ "token có `sub` sai bị từ chối ở bước nào, lỗi gì" hay "với một account dùng chung cho staging và production, credential staging lộ thì phá được gì". Câu tra cứu được bị loại, ví dụ "OIDC provider chứng minh điều gì" hay "dòng 21-25 làm gì".

### Học concept mới

Khi tuần có concept user chưa từng gặp:

1. Cược về bài toán mà concept đó giải quyết, không cược về chính concept. Ví dụ, chưa biết OIDC thì cược câu "pipeline cần quyền deploy vào AWS, cấp quyền thế nào để lỡ lộ thì thiệt hại nhỏ nhất".
2. Brief dạy concept bằng cách so với phương án user vừa nêu.
3. User hỏi Claude thoải mái để hiểu (Learn mode). Hỏi để hiểu được khuyến khích; nhờ Claude làm hộ phần tư duy thì không.
4. Kiểm concept bằng thí nghiệm thật ở bước Phá và đo, không chỉ tin lời Claude. Fact ở mức Verify (tên action IAM, giá trị mặc định, giới hạn của service) được đối chiếu với tài liệu chính thức.
5. Nhớ lại không cần AI ở bước Giảng dưới áp lực và ở phần ôn giãn cách.

### Thang gợi ý khi user không có hướng tiếp cận

User bắt đầu ở bậc 0. Kẹt quá khoảng 10 phút thì Claude hạ xuống bậc kế tiếp, không nhảy thẳng tới lời giải.

- **Bậc 0, đặt khung bài toán:** hệ thống cần đạt điều gì, cái gì có thể hỏng, ràng buộc là gì, và cần biết thêm gì mới quyết được. Bậc này không cần kiến thức domain; danh sách câu hỏi user viết ra được tính là cược hợp lệ.
- **Bậc 1, phép so sánh:** Claude so concept với thứ user đã biết, user tự suy tiếp.
- **Bậc 2, chọn giữa các phương án:** Claude đưa 2-3 phương án thật, user chọn một và dự đoán mỗi phương án hỏng ở đâu.
- **Bậc 3, lời giải mẫu:** Claude giải mẫu một bài tương tự, rồi user tự làm bài thật.

Câu nào phải xuống bậc 3 được ghi "chưa tự làm được" trong study-guide và tự động vào phần ôn giãn cách của các tuần sau.

Mỗi cược trong notebook ghi "Bậc gợi ý: N", là bậc thấp nhất đã dùng trước khi user trả lời (0 là tự làm). Hỏi để hiểu đề ở Learn mode không tính là xuống thang nhưng được ghi chú cạnh nhãn. Tỷ lệ cược đúng (đánh giá ở Tuần 17) tính riêng cho cược bậc 0 và cược bậc 1-3, vì cược có hỗ trợ không còn là dự đoán độc lập.

## Lệnh, cấu trúc và những việc không làm

Lệnh dưới đây là đúng lệnh pipeline [.github/workflows/ci-cd.yml](.github/workflows/ci-cd.yml) chạy, để kết quả ở máy và ở CI giống nhau.

- Quét bí mật: `gitleaks git --redact --no-banner .` (CI chạy bước này đầu tiên, trước test và build).
- Build: `dotnet build ContractHub.slnx`.
- Test: `dotnet test ContractHub.slnx`. Test tích hợp dùng Testcontainers nên cần Docker đang chạy.
- Chạy local: `docker compose up` (Postgres và Valkey), rồi `dotnet run --project src/ContractHub.Api`.
- Chạy migration như pipeline: `dotnet run --project src/ContractHub.Api -- --migrate-only`.
- Deploy một image: `bash scripts/deploy.sh <staging|production> <image-uri>` (cần credential của role CI môi trường đó).
- Hạ tầng: `terragrunt apply` trong `infra/envs/<env>/<root>`, chạy tay bằng profile `Phong-A56`. Pipeline không chạy Terraform.

Cấu trúc: `src/ContractHub.Api` là composition root; `src/ContractHub.Modules.Contracts` và `src/ContractHub.Modules.Orders` là hai module chỉ biết nhau qua interface công khai (ADR-002); `tests/ContractHub.Api.Tests` chứa toàn bộ test; `infra/modules` là module Terraform dùng chung, `infra/envs/<env>/<root>` là root theo môi trường, `infra/cross-account` là OIDC provider và role CI; `.claude/` chứa deny rule và hook của project.

Những việc không làm:

- Không đọc `.env`, `*.tfstate*`, `*.tfvars` hay file khoá; `.claude/hooks/guard.js` chặn và ghi vào `.claude/hooks/blocked.log`.
- Không chạy `terraform` hay `terragrunt` `apply` hoặc `destroy` trên production, không `rm -rf`, không `git push --force`.
- Không push image với tag `latest` hay ghi đè tag; ECR là `IMMUTABLE`, tag là commit SHA.
- Không cấp thêm quyền cho role CI khi chưa có lỗi `AccessDenied` thật chứng minh cần quyền đó.
- Không sửa bug mà user chưa tự thấy triệu chứng (xem mục bên dưới).

Lỗi agent lặp lại lần thứ hai thì thành một dòng rule ở đây, kèm ngày:

- (chưa có)

## Claude tự do code (không cần hỏi)

- Toàn bộ implementation ở Build mode: entity, DbContext, repository, API endpoint, test, benchmark, Dockerfile, docker-compose, Terraform HCL, CI YAML.
- Bản nháp ADR (`docs/adr/ADR-NNN-*.md`, theo [templates/ADR.md](../../templates/ADR.md)), sau khi user đã viết Decision và Why ở bước Đặt cược. Claude viết Context, Requirements, Constraints, Options, Trade-offs và Reversal Conditions, rồi chỉ ra chỗ Decision/Why của user còn yếu.
- Study-guide cho từng tuần (`docs/study-guides/week-NN.md`, theo [templates/STUDY-GUIDE.md](../../templates/STUDY-GUIDE.md)).
- Fix lỗi biên dịch, lỗi syntax và các việc mức Delegate (tra thumbprint, đặc thù provider, cờ CLI).
- Fix bug hoặc scenario cố ý của tuần đó (captive dependency Tuần 1, property bị EF Core âm thầm loại khỏi model Tuần 3, lost update Tuần 4, poison message Tuần 24...), với hai điều kiện bắt buộc:
  1. User đã đặt cược về triệu chứng và đã tự thấy triệu chứng bằng công cụ thật ở bước Phá và đo. Không fix một bug user chưa tự thấy.
  2. Code xong, ghi ngay tóm tắt vào `docs/notebook/weekNN-anw.md`: đã sửa file nào, cơ chế gì, vì sao chọn cách này chứ không phải cách khác. Viết ở mức Architect và Verify (đủ để user tự giải thích trong phỏng vấn), không chép lại code.

## Study-guide là hợp đồng, không phải gợi ý

Mỗi tuần phải có `docs/study-guides/week-NN.md` theo [templates/STUDY-GUIDE.md](../../templates/STUDY-GUIDE.md): ôn giãn cách, Đặt cược, Brief, Build và soát, Phá và đo, Giảng dưới áp lực, Completion Criteria và Còn lại trước khi đóng Tuần N. Thiếu study-guide thì tuần đó chưa xong, dù code đã chạy được. Các study-guide từ Tuần 13 trở về trước giữ khuôn cũ (bảy mục, theo [week-03.md](docs/study-guides/week-03.md)), không viết lại.

**Viết file ngay khi bắt đầu tuần mới, không đợi tới lúc xong.** Khi user nói "bắt đầu tuần N" hoặc tương đương, Claude tạo ngay `docs/study-guides/week-NN.md` ở dạng khung: link ROADMAP/Month, mục Ôn giãn cách với 3 câu đã chọn, mục Đặt cược với các câu cược lấy từ mục "Đặt cược" của tuần trong `months/month-0N-*.md` (hoặc do Claude soạn theo Luật đặt câu hỏi nếu month file còn khuôn cũ), các mục còn lại để "chưa làm". File được cập nhật dần qua từng bước, không viết một lần ở cuối (rút kinh nghiệm Tuần 9: viết sau khi xong khiến study-guide thành báo cáo tổng kết thay vì khung dẫn dắt).

**Mọi tuần có notebook phải được study-guide tham chiếu đủ ba phần.** Rút kinh nghiệm từ Tuần 4 và Tuần 5 (rà soát 2026-10-22): mỗi `docs/study-guides/week-NN.md` có `docs/notebook/weekNN-anw.md` tương ứng phải có (1) link tới file notebook ngay ở mục Đặt cược (với study-guide khuôn cũ là mục "Tự trả lời trước khi đọc code"), (2) một mục "Hands-on — tóm tắt" tóm lược việc đã build và thí nghiệm đã chạy, trỏ đúng chỗ trong notebook, (3) mục "Còn lại trước khi đóng Tuần N" liệt kê rõ việc đã xong và chưa xong, kể cả ADR chưa phản biện hoặc hạ tầng chưa destroy. Thiếu một trong ba phần thì study-guide chưa đồng bộ với notebook, phải tự rà soát lại khi phát hiện.

**Checkbox trong mục "Còn lại trước khi đóng Tuần N" không ghi lại trạng thái bằng chữ.** `- [ ]` đã tự nói "chưa làm", `- [x]` đã tự nói "đã làm". Không thêm "— **chưa làm**" hay "— đã làm" lặp lại trạng thái checkbox (phát hiện ở Tuần 9, 2026-10-22). Chữ sau checkbox chỉ dùng để giải thích thêm (lý do, số liệu, pointer tới file khác).

**Không bao giờ tham chiếu "(mục N)" bằng số trần, ở bất cứ đâu trong study-guide hay checklist; luôn kèm tên mục.** Viết "(mục Phá và đo)" thay vì "(mục 4)". Khi trỏ vào nội dung của ADR hay file khác, trỏ đúng tên mục có nội dung thật trong file đó, ví dụ "Tự phản biện ADR-009" ghi "(mục Why/Trade-offs)". Phát hiện ở Tuần 9, 2026-10-22: user hỏi lại "mục 5 là gì" vì chỉ ghi số.

**Một tuần không gánh nợ của nhiều tuần trước.** Việc tồn từ tuần trước chỉ được mang sang nếu nó là cược, thí nghiệm hoặc phần giảng còn thiếu. Việc implementation tồn đọng thì Claude tự làm ở Build mode hoặc chuyển thành Optional, không thành mục checklist của user (rút kinh nghiệm Tuần 14: checklist phình tới khoảng 17 việc vì cộng nợ của Tuần 10, 12, 13 và lane AI-DEV).

## Văn phong trong `docs/` — cấm caveman, cấm cộc mất đầu mất đuôi

Mọi file trong `docs/` (ADR, study-guide, notebook, README) viết câu đầy đủ chủ ngữ, vị ngữ, bổ ngữ, kể cả khi đang bật caveman mode ở chat. Caveman chỉ áp dụng cho trả lời trong chat, không bao giờ áp dụng cho nội dung ghi vào file persist.

Tiêu đề và câu trong doc không được cộc tới mức thiếu object khiến người đọc không biết "cái gì". Ví dụ sai: "Vì sao đo rồi mới quyết, không quyết theo tài liệu AWS" (đo cái gì? quyết cái gì?). Đúng: "Vì sao đo latency thật của ALB-direct và API Gateway rồi mới quyết chọn đường nào, không quyết theo tài liệu AWS suông". Mục tiêu của doc là người đọc lại sau nhiều tháng (hoặc lúc phỏng vấn) hiểu ngay mà không phải đoán. Phát hiện ở ADR-009, 2026-10-22.

## Vì sao đổi cách học (2026-12-04)

Sau Tuần 13-14, user nhận thấy ba vấn đề: khuôn cũ kéo mỗi tuần về đọc code từng dòng (ví dụ các câu hỏi về `ci-deploy-role.tf` theo số dòng), tuần bị phình vì gánh nợ implementation, và câu hỏi tra cứu được thì tự trả lời không còn ý nghĩa khi AI trả lời được. Vòng học mới dựa trên các nguồn sau; chi tiết đánh giá nằm ở plan ngày 2026-12-04.

- Pretesting và productive failure (tự giải trước, được dạy sau) có bằng chứng mạnh: meta-analysis của Sinha và Kapur (2021, 53 nghiên cứu) cho g = 0,36, và 0,87 sau khi hiệu chỉnh publication bias. Với người học chưa có nền, cách dạy trước lại thắng, nên mới có thang gợi ý.
- Dunlosky và cộng sự (2013) xếp practice testing và distributed practice ở mức hữu ích cao, self-explanation (lõi của "kỹ thuật Feynman") ở mức trung bình. Vì vậy giảng lại chỉ là bước chốt, và có người chất vấn để không giải thích trôi chảy mà sai.
- AI không có guardrail làm hại việc học (Bastani và cộng sự, PNAS 2025: điểm thi không có AI giảm 17%); tutor chỉ gợi từng bước thì cải thiện việc học (Kestin và cộng sự, 2025). Nghiên cứu của Anthropic (2026-01) cho thấy người giao việc sinh code cho AI hiểu kém hơn 17%, kém nhất ở debug, còn người dùng AI để hỏi khái niệm thì giữ được mức hiểu. Đó là lý do tách Build mode và Learn mode.
