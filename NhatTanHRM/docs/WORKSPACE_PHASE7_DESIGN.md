# Giai đoạn 7 — thông báo, tài liệu chung và thùng rác

> **Tài liệu lịch sử:** các cơ chế release/kích hoạt/readiness nêu dưới đây đã được thay thế theo yêu cầu tái cấu trúc05/12/2026. Quy trình hiện hành: [DEVELOPMENT_WORKFLOW.md](DEVELOPMENT_WORKFLOW.md), [SOFTWARE_RELEASE_RUNBOOK.md](SOFTWARE_RELEASE_RUNBOOK.md) và [ARCHITECTURE_SIMPLIFICATION.md](ARCHITECTURE_SIMPLIFICATION.md). Không chạy lại tool hoặc bật cờ Phase theo hướng dẫn cũ.


> Trạng thái hiện hành đã tới GĐ8 ở mức nguồn/offline; tài liệu này giữ thiết kế giai đoạn lịch sử. Xem [thiết kế GĐ8](WORKSPACE_PHASE8_DESIGN.md) và [bàn giao GĐ8](CODEX_HANDOFF_WORKSPACE_PHASE8.md). Không tự kích hoạt hoặc áp migration.

Ngày 05/12/2026. Hoàn tất mã nguồn và kiểm chứng offline trong phạm vi bàn giao. Chưa nghiệm thu vận hành, chưa apply migration hoặc kích hoạt module. Không chuyển sang GĐ8.

## Khôi phục

Khôi phục task giữ WorkTaskId, trạng thái, tiến độ, kết quả và lịch sử. Quyền Restore170 không thay thế View/SharedView, membership và privacy hiện hành. Workspace, nhóm và cha phải hoạt động trước; không khôi phục dây chuyền hoặc tái cấp quyền. Task mở kiểm roster/reviewer hiện hành; task đóng giữ nhân sự lịch sử. Dữ liệu review không hợp lệ bị chặn để rà soát riêng. Checklist và tệp dùng quyền chi tiết tương ứng, kiểm phiên bản task và trạng thái; tệp cần còn bản gốc.

## Tài liệu chung

WorkWorkspaceDocuments lưu metadata, RowVersion và trạng thái archive; tệp GUID trong PrivateUploads/WorkspaceDocuments. Máy chủ kiểm phần mở rộng, dung lượng 1–10 MB và đường dẫn, chọn MIME theo whitelist. Download qua action kiểm quyền View/SharedView/Download, membership và capability nguồn. Upload/archive/restore cần ManageDocuments171 cùng quyền quản lý nguồn, phiên bản workspace; đổi trạng thái còn cần phiên bản document. Lưu trữ giữ tệp gốc. Cleanup chỉ xóa tệp do chính request vừa tạo thành công, không xóa tệp có sẵn khi trùng tên hoặc lưu lỗi.

## Thông báo và nhắc hạn

Sáu loại Assigned/Workflow/Comment/Mention/DueSoon/Overdue có chế độ Off/Inbox/InboxAndPush, mặc định InboxAndPush; lead mặc định60, hợp lệ1–10080 phút. Preference gắn user, cập nhật cả sáu dòng với concurrency token, có audit riêng tư. Không tự grant quyền SavePreference. PK preference nonclustered để tránh vượt giới hạn clustered key SQL Server.

WorkTaskNotices tập trung phát notice trong transaction nghiệp vụ; kiểm tài khoản/employee hoạt động, quyền V2, membership/privacy, preference và dedup. Inbox/Open/push kiểm lại quyền và lựa chọn. Reminder cũ không hợp lệ khi đổi deadline, task đóng hoặc archive.

Reminder worker chỉ opt-in Production, kiểm readiness trước tạo scope. Tick dùng Serializable và application lock chung module, cursor theo WorkTaskId, mặc định25 task/lượt, clamp1–100; chạy mỗi phút. Người nhận là creator/assignee còn hợp lệ. DueSoon một lần/deadline/người trong cửa sổ lead; Overdue tối đa một lần/ngày Việt Nam/deadline/người. Chỉ tạo inbox; push qua worker hiện có. WorkReminders.Enabled và WorkRecurring.Enabled giữ false.

## Giao diện và giới hạn

Collaboration có preference, tài liệu và các danh sách thùng rác; mỗi danh sách tối đa100 bản ghi phù hợp, chưa có paging cho phần vượt cap. Form POST có CSRF và tokens; JS chụp FormData trước freeze, ngăn submit lặp, giữ draft khi409/session/network và dùng textContent cho lỗi. Thành công hỏi trước reload khi form khác còn draft; beforeunload cảnh báo nội dung chưa lưu.

Sidebar có nhóm Công việc riêng; khi readiness=false hiển thị mục vô hiệu hóa “Chưa kích hoạt”. Khi ready vẫn cần quyền qua SidebarServiceV2. Chưa kiểm quyền thực tế admin/hoang2103; mục menu không chứng minh họ được truy cập.

## Schema và phát hành

Migration 20261205064814_AddWorkCollaboration thêm WorkNotificationPreferences, WorkWorkspaceDocuments, WorkReminderCursors, WorkPreferenceAudits và permissions170–171 explicit-only, DefaultEligible=false; FK Restrict. Catalog workspace-7, registry endpoint-workspace-7.0 với262 declarations. Bảy readiness flags false, gồm CollaborationReady. SQL đã sinh offline; không apply, backfill, grant hoặc bypass signed release guard. Tám workspace migrations nguồn chưa áp theo bàn giao; chưa tái kiểm DB thật.

## Bằng chứng

App/Razor và sáu test projects build0 lỗi/0 cảnh báo. Offline: Workspace1688 + Authorization130 + Scheduling83 + Attendance51 + Notification34 =1986 kiểm tra; Workspace xác nhận0 SQL connections. ApprovalWorkflow chỉ build. Bảy browser fixtures dùng JS thật, HTML/fetch mock và route chặn network:11+14+7+8+11+18+17=86 kiểm tra. Node syntax và git diff --check qua. Logs ở artifacts/workspace-phase7; scripts ở tools/workspace-phase7.

Chưa chạy SQL concurrency/rowversion/FK/query execution, HTTP auth/CSRF/IDOR thật, Razor/responsive/a11y tích hợp, live inbox/push, file+SQL rollback hoặc worker thật. Fixture và SQL generation không thay thế các nghiệm thu này.
