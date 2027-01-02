import { fitmentReadOptions } from './pages/parts-fitment-reference-model.mjs';
import { catalogIdentityReadOptions } from './pages/partIdentityModel.mjs';
import { stockCardReadOptions } from './pages/stockCardModel.mjs';
export const fmtMoney = (n) => Number(n || 0).toLocaleString('vi-VN') + ' đ';
export const fmtNum = (n) => Number(n || 0).toLocaleString('vi-VN');
export const fmtDT = (s) => (s ? new Date(s).toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' }) : '—');
export const fmtDate = (s) => (s ? new Date(s).toLocaleDateString('vi-VN') : '—');

let onUnauthorizedHandler = null;
export function setUnauthorizedHandler(fn) {
  onUnauthorizedHandler = fn;
}

export async function api(path, opts = {}) {
  const catalogRead = catalogIdentityReadOptions(path, opts);
  const stockCardRead = stockCardReadOptions(path, opts);
  const headers = { 'X-Api-Key': stockCardRead ? opts.stockCardCredential : catalogRead ? opts.catalogCredential : (localStorage.getItem('miniparts_apikey') || 'demo-parts') };
  if (opts.body !== undefined) headers['Content-Type'] = 'application/json';
  const res = await fetch(path, {
    method: opts.method || 'GET',
    credentials: 'same-origin',
    headers,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined,
    ...fitmentReadOptions(path, opts),
    ...catalogRead,
    ...stockCardRead,
  });
  if (stockCardRead?.signal.aborted) throw new DOMException('Stock card read aborted', 'AbortError');
  if (catalogRead?.signal.aborted) throw new DOMException('Catalog read aborted', 'AbortError');
  if (res.status === 401) {
    if (onUnauthorizedHandler) onUnauthorizedHandler();
    throw new Error('AUTH_REQUIRED');
  }
  const text = await res.text();
  let data = null;
  try {
    data = text ? JSON.parse(text) : null;
  } catch {
    data = { raw: text };
  }
  if (!res.ok) throw new Error(data?.error || data?.message || `Lỗi HTTP ${res.status}`);
  return data;
}
api.get = (path) => api(path, { method: 'GET' });
api.post = (path, body) => api(path, { method: 'POST', body });
api.del = (path) => api(path, { method: 'DELETE' });

export function downloadTableExport(kind, title, columns, rows) {
  return exportCurrentTable(kind, title, columns, rows);
}

export async function downloadExport(url, fallbackName, opts = {}) {
  const headers = { 'X-Api-Key': localStorage.getItem('miniparts_apikey') || 'demo-parts' };
  if (opts.body !== undefined) headers['Content-Type'] = 'application/json';
  const res = await fetch(url, {
    method: opts.method || 'GET',
    credentials: 'same-origin',
    headers,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined,
  });
  if (res.status === 401) {
    if (onUnauthorizedHandler) onUnauthorizedHandler();
    throw new Error('AUTH_REQUIRED');
  }
  if (!res.ok) {
    const errTxt = await res.text();
    let msg = `Xuất tệp thất bại (HTTP ${res.status})`;
    try {
      const j = JSON.parse(errTxt);
      if (j?.error) msg = j.error;
    } catch (parseErr) {
      console.warn('[MiniParts] Lỗi đọc JSON phản hồi xuất tệp:', parseErr);
    }
    throw new Error(msg);
  }
  const blob = await res.blob();
  const blobUrl = URL.createObjectURL(blob);
  const isPdf = /\.pdf(\?|$)/i.test(fallbackName || '') || /\.pdf(\?|$)/i.test(url || '') || blob.type === 'application/pdf';
  if (isPdf && typeof window !== 'undefined' && typeof window.__VINACORE_OPEN_PDF_PREVIEW__ === 'function') {
    window.__VINACORE_OPEN_PDF_PREVIEW__({
      url: blobUrl,
      title: opts?.body?.title || fallbackName,
      fileName: fallbackName,
      revokeOnClose: true,
    });
    return;
  }
  const a = document.createElement('a');
  a.href = blobUrl;
  a.download = fallbackName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(blobUrl), 2000);
}

export function exportCurrentTable(kind, title, columns, rows) {
  const isXlsx = kind === 'xlsx';
  const url = isXlsx ? '/api/v1/export/table.xlsx' : '/api/v1/export/table.pdf';
  const slug = title
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/(^-|-$)/g, '');
  const filename = `${slug || 'du-lieu-miniparts'}.${kind}`;
  return downloadExport(url, filename, {
    method: 'POST',
    body: { title, columns, rows },
  });
}

export const STATUS_MAP = {
  Draft: ['Nháp', 'secondary'],
  Pending: ['Chờ xử lý', 'secondary'],
  Submitted: ['Chờ duyệt', 'info'],
  Level1Approved: ['Đã duyệt cấp 1', 'info'],
  Approved: ['Đã duyệt', 'info'],
  Published: ['Đã ban hành', 'success'],
  Verified: ['Đã xác minh', 'info'],
  Accepted: ['CQT đã chấp nhận', 'success'],
  Signed: ['Đã ký số XAdES', 'info'],
  SentToCqt: ['Đã gửi CQT', 'primary'],
  Sent: ['Đã gửi', 'info'],
  Unpaid: ['Chưa thanh toán', 'warning'],
  PostedAP: ['Đã ghi sổ AP 331', 'success'],
  Ordered: ['Đã đặt hàng', 'primary'],
  PartiallyReceived: ['Đã nhận một phần', 'warning'],
  Received: ['Đã nhập kho', 'success'],
  DiscrepancyBlocked: ['Chặn lệch số liệu', 'danger'],
  Closed: ['Đã đóng', 'secondary'],
  Open: ['Đang mở', 'info'],
  Cancelled: ['Đã hủy', 'danger'],
  Active: ['Đang hoạt động', 'success'],
  Paid: ['Đã thanh toán', 'success'],
  Partial: ['Thanh toán một phần', 'warning'],
  Quarantined: ['Đã cách ly', 'danger'],
  Planned: ['Kế hoạch', 'secondary'],
  InTransit: ['Đang vận chuyển', 'info'],
  Arrived: ['Đã cập cảng', 'info'],
  CustomsCleared: ['Đã thông quan', 'primary'],
  Picking: ['Đang lấy hàng', 'warning'],
  Packed: ['Đã đóng gói', 'info'],
  Dispatched: ['Đã giao hàng', 'primary'],
  Inspecting: ['Đang kiểm định', 'warning'],
  Rejected: ['Từ chối', 'danger'],
  Settled: ['Đã giải quyết', 'success'],
  Confirmed: ['Đã xác nhận & trừ kho', 'info'],
  Shipped: ['Đã xuất giao', 'success'],
  Delivered: ['Đã giao nhận', 'success'],
  Created: ['Mới tạo', 'secondary'],
  Requested: ['Yêu cầu mới', 'warning'],
  Reserved: ['Đã giữ tồn kho', 'info'],
  Issued: ['Đã xuất xưởng', 'success'],
  ReturnedUnused: ['Đã hoàn trả thừa', 'primary'],
  Discrepancy: ['Nhận có sai lệch', 'danger'],
  Scheduled: ['Đã lên lịch kiểm kê', 'secondary'],
  Counting: ['Đang kiểm đếm mù', 'warning'],
  Normal: ['Bình thường', 'success'],
  Warning: ['Cảnh báo công nợ', 'warning'],
  Blocked: ['Khóa tín dụng', 'danger'],
  Suspended: ['Tạm ngưng', 'danger'],
  Overdue: ['Quá hạn thanh toán', 'danger'],
  Completed: ['Hoàn tất', 'success'],
  Success: ['Thành công', 'success'],
  Failed: ['Thất bại', 'danger'],
  IN: ['Nhập kho (+)', 'success'],
  OUT: ['Xuất kho (-)', 'warning'],
  ADJUST: ['Điều chỉnh tồn', 'primary'],
  ORDER_OUT: ['Xuất bán sỉ đại lý', 'info'],
  ORDER_CANCEL: ['Hoàn kho hủy đơn', 'secondary'],
  PO_IN: ['Nhập theo đơn mua hàng (+)', 'success'],
  WORKSHOP_OUT: ['Xuất phiếu sửa chữa xưởng (-)', 'warning'],
  WORKSHOP_RETURN: ['Hoàn trả từ xưởng (+)', 'primary'],
  TRANSFER_OUT: ['Xuất điều chuyển (-)', 'info'],
  TRANSFER_IN: ['Nhận điều chuyển (+)', 'success'],
  CYCLE_ADJUST: ['Điều chỉnh kiểm kê', 'primary'],
  RMA_IN: ['Nhập phiếu trả hàng đại lý (+)', 'primary'],
  ConvertedToPo: ['Đã chuyển đơn mua hàng', 'success'],
  ConvertedToOrder: ['Đã chuyển đơn bán sỉ', 'success'],
  Receiving: ['Đang nhận tại cổng kho', 'warning'],
  IQC_Inspecting: ['Đang kiểm tra chất lượng đầu vào', 'warning'],
  PutawayPending: ['Chờ cất hàng lên kệ', 'info'],
  Posted: ['Đã ghi sổ kho', 'primary'],
  Matched3Way: ['Đã đối khớp 3 bên', 'success'],
  Matched: ['Khớp 3 bên (≤0,5%)', 'success'],
  PendingFromTech: ['Chờ kỹ thuật viên nộp xác cũ', 'warning'],
  ReceivedAtCoreBin: ['Đã thu vào kệ xác cũ', 'info'],
  InspectedForWarranty: ['Đã kiểm định bảo hành', 'primary'],
  ReturnedToOem: ['Đã trả về hãng sản xuất', 'success'],
  Scrapped: ['Đã thanh lý phế liệu', 'secondary'],
  Restocked: ['Đã nhập hoàn kho', 'success'],
  CreditIssued: ['Đã giảm trừ công nợ', 'primary'],
  RechargeDue: ['Cần sạc bảo dưỡng (>60 ngày)', 'danger'],
  Good: ['Hàng đạt chuẩn', 'success'],
  Quarantine: ['Khu cách ly hàng lỗi', 'danger'],
  Stock: ['Đặt định kỳ', 'info'],
  VOR: ['Khẩn cấp xe nằm xưởng', 'danger'],
  Warranty: ['Bảo hành chính hãng', 'primary'],
  Campaign: ['Chiến dịch kỹ thuật', 'warning'],
  Shortage: ['Thiếu hàng', 'warning'],
  Overage: ['Thừa hàng', 'info'],
  Damaged: ['Hư hỏng', 'danger'],
  Allocated: ['Đã phân bổ đủ', 'success'],
  PartiallyAllocated: ['Phân bổ một phần', 'warning'],
  Staff: ['Nhân viên kho', 'secondary'],
  WarehouseManager: ['Trưởng kho', 'info'],
  PurchasingManager: ['Trưởng bộ phận mua hàng', 'primary'],
  SalesManager: ['Trưởng kinh doanh đại lý', 'primary'],
  ChiefAccountant: ['Kế toán trưởng', 'warning'],
  Admin: ['Quản trị hệ thống', 'danger'],
};

export function viStatus(s) {
  if (s == null || s === '') return '—';
  const entry = STATUS_MAP[s];
  return entry ? entry[0] : String(s);
}

export function splitMediaList(raw = '') {
  const s = String(raw || '').trim();
  if (!s) return [];
  return s.split(/(?:\r?\n|;\s*(?=https?:|data:|\/)|(?<!base64),\s*(?=https?:|data:|\/))/i).map((x) => x.trim()).filter(Boolean);
}

export function isVideoMediaSrc(src = '') {
  const s = String(src || '').trim();
  return /^data:video\//i.test(s) || /\.(mp4|webm|mov|m4v)(\?|$)/i.test(s);
}

export function isPdfMediaSrc(src = '') {
  const s = String(src || '').trim();
  return /^data:application\/pdf/i.test(s) || /\.pdf(\?|$)/i.test(s);
}

export function buildPartSvgDataUrl(sku = '', name = '') {
  const code = String(sku || 'PT-OEM').slice(0, 12).replace(/[<>&"']/g, '');
  const label = String(name || 'Phụ tùng chính hãng').slice(0, 20).replace(/[<>&"']/g, '');
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 120 120"><defs><linearGradient id="p" x1="0" y1="0" x2="1" y2="1"><stop offset="0%" stop-color="#ecfdf5"/><stop offset="100%" stop-color="#a7f3d0"/></linearGradient></defs><rect width="120" height="120" rx="16" fill="url(#p)" stroke="#059669" stroke-opacity="0.35"/><circle cx="60" cy="46" r="22" fill="#065f46" fill-opacity="0.14" stroke="#047857" stroke-width="3"/><circle cx="60" cy="46" r="8" fill="#047857"/><text x="60" y="88" text-anchor="middle" font-family="Segoe UI,Arial,sans-serif" font-size="11" font-weight="800" fill="#064e3b">${code}</text><text x="60" y="104" text-anchor="middle" font-family="Segoe UI,Arial,sans-serif" font-size="8.5" font-weight="600" fill="#334155">${label}</text></svg>`;
  return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`;
}

export function getPartMediaExtras(sku) {
  if (!sku) return { imageOverride: '', fileMedia: '' };
  try {
    const raw = localStorage.getItem(`miniparts_media_${String(sku).toUpperCase()}`);
    if (raw) return JSON.parse(raw);
  } catch (err) {
    console.warn('[MiniParts] Không đọc được cache media từ localStorage:', err);
  }
  return { imageOverride: '', fileMedia: '' };
}

export function savePartMediaExtras(sku, extras) {
  if (!sku) return;
  try {
    localStorage.setItem(`miniparts_media_${String(sku).toUpperCase()}`, JSON.stringify(extras || {}));
  } catch (err) {
    console.warn('[MiniParts] Không lưu được cache media vào localStorage:', err);
  }
}
