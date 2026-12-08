import { NotebookPen } from "lucide-react";
import { DailyCheckinForm } from "./DailyCheckinForm";
import { WaterLogSection } from "./WaterLogSection";

/**
 * Thẻ "Nhật ký hằng ngày" (F2): nước uống, bước chân, giờ ngủ, tất cả nhập tay.
 * Không đặt mục tiêu nước (chưa có nguồn khoa học đã xác minh), chỉ hiển thị tổng.
 */
export function DailyLogPanel() {
  return (
    <div className="bg-slate-900/80 border border-slate-800 rounded-2xl p-6 space-y-5">
      <div>
        <h2 className="text-lg font-bold text-white flex items-center gap-2">
          <NotebookPen className="h-5 w-5 text-emerald-400" />
          <span>Nhật Ký Hằng Ngày (nhập tay)</span>
        </h2>
        <p className="text-xs text-slate-400">
          Bạn tự nhập nước uống, bước chân và giờ ngủ; ứng dụng không đọc từ thiết bị đeo hay điện thoại.
        </p>
      </div>

      <WaterLogSection />

      <div className="border-t border-slate-800" />

      <DailyCheckinForm />
    </div>
  );
}
