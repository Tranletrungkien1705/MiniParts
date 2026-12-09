export const fmtMoney = (n) => Number(n || 0).toLocaleString('vi-VN') + ' đ';
export const fmtNum = (n) => Number(n || 0).toLocaleString('vi-VN');
export const fmtDT = (s) => (s ? new Date(s).toLocaleString('vi-VN', { dateStyle: 'short', timeStyle: 'short' }) : '—');
export const fmtDate = (s) => (s ? new Date(s).toLocaleDateString('vi-VN') : '—');

let onUnauthorizedHandler = null;
export function setUnauthorizedHandler(fn) {
  onUnauthorizedHandler = fn;
}

export async function api(path, opts = {}) {
  const headers = { 'X-Api-Key': localStorage.getItem('miniparts_apikey') || 'demo-parts' };
  if (opts.body !== undefined) headers['Content-Type'] = 'application/json';
  const res = await fetch(path, {
    method: opts.method || 'GET',
    credentials: 'same-origin',
    headers,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined,
  });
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
    } catch {}
    throw new Error(msg);
  }
  const blob = await res.blob();
  const blobUrl = URL.createObjectURL(blob);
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
  Draft: ['Nháp (Draft)', 'secondary'],
  Approved: ['Đã duyệt (Approved)', 'info'],
  Ordered: ['Đã đặt NCC (Ordered)', 'primary'],
  PartiallyReceived: ['Nhận một phần', 'warning'],
  Received: ['Đã nhập đủ (Received)', 'success'],
  Cancelled: ['Đã hủy', 'danger'],
  Confirmed: ['Đã xác nhận & Trừ kho', 'info'],
  Shipped: ['Đã xuất giao', 'success'],
  Requested: ['Yêu cầu mới (Requested)', 'warning'],
  Reserved: ['Đã giữ tồn (Reserved)', 'info'],
  Issued: ['Đã xuất xưởng (Issued)', 'success'],
  ReturnedUnused: ['Đã trả lại thừa', 'primary'],
  InTransit: ['Đang vận chuyển (In-Transit)', 'info'],
  Discrepancy: ['Nhận có sai lệch', 'danger'],
  Scheduled: ['Lên lịch kiểm kê', 'secondary'],
  Counting: ['Đang đếm mù (Counting)', 'warning'],
  Submitted: ['Chờ duyệt chênh lệch', 'info'],
  Rejected: ['Yêu cầu đếm lại', 'danger'],
  Normal: ['Bình thường', 'success'],
  Warning: ['Cảnh báo công nợ', 'warning'],
  Blocked: ['Khóa tín dụng', 'danger'],
  Active: ['Hoạt động', 'success'],
  Suspended: ['Tạm ngưng', 'danger'],
  IN: ['Nhập kho (+)', 'success'],
  OUT: ['Xuất kho (-)', 'warning'],
  ADJUST: ['Điều chỉnh', 'primary'],
  ORDER_OUT: ['Xuất đơn B2B', 'info'],
  ORDER_CANCEL: ['Hoàn kho hủy đơn', 'secondary'],
  PO_IN: ['Nhập từ PO NCC (+)', 'success'],
  WORKSHOP_OUT: ['Xuất xưởng RO (-)', 'warning'],
  WORKSHOP_RETURN: ['Hoàn trả từ RO (+)', 'primary'],
  TRANSFER_OUT: ['Xuất điều chuyển (-)', 'info'],
  TRANSFER_IN: ['Nhận điều chuyển (+)', 'success'],
  CYCLE_ADJUST: ['Điều chỉnh kiểm kê', 'primary'],
  RMA_IN: ['Nhập hàng trả B2B (+)', 'primary'],
  ConvertedToPo: ['Đã chuyển sang PO', 'success'],
  Receiving: ['Đang nhận cổng kho', 'warning'],
  IQC_Inspecting: ['Đang kiểm IQC', 'warning'],
  PutawayPending: ['Chờ xếp kệ (Putaway)', 'info'],
  Posted: ['Đã nhập sổ kho', 'primary'],
  Matched3Way: ['Đã đối khớp 3 chiều', 'success'],
  Matched: ['Khớp 3 chiều (≤0.5%)', 'success'],
  DiscrepancyBlocked: ['Lệch hóa đơn (Khóa)', 'danger'],
  Pending: ['Chờ đối khớp', 'secondary'],
  PendingFromTech: ['Chờ KTV nộp xác cũ', 'warning'],
  ReceivedAtCoreBin: ['Đã thu vào kệ Core', 'info'],
  InspectedForWarranty: ['Đã kiểm định BH', 'primary'],
  ReturnedToOem: ['Đã trả hãng OEM', 'success'],
  Scrapped: ['Thanh lý phế liệu', 'secondary'],
  Restocked: ['Đã nhập hoàn kho', 'success'],
  CreditIssued: ['Đã cấn trừ công nợ', 'primary'],
  RechargeDue: ['Cần sạc bảo dưỡng (>60d)', 'danger'],
  Good: ['Hàng tốt (Good)', 'success'],
  Quarantine: ['Khu cách ly (IQC lỗi)', 'danger'],
};
