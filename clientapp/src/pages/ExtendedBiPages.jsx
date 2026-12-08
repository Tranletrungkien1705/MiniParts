import React, { useEffect, useState } from 'react';
import { api, exportCurrentTable, fmtMoney, fmtNum } from '../api';
import { PaginationBar, StatusBadge, SvgHorizontalBarChart, usePagination } from '../components/UiComponents';

// ===== R4: BÁO CÁO NHẬP - XUẤT - TỒN TT200 MẪU S10/S11-DN =====
export function ReportNxtTt200Page({ setSubbarActions, onOpenPart, flash }) {
  const [data, setData] = useState(null);
  const [whFilter, setWhFilter] = useState('');
  const [days, setDays] = useState(30);

  async function load() {
    try {
      const res = await api(`/api/v1/reports/nxt-tt200?warehouse=${encodeURIComponent(whFilter)}&days=${days}`);
      setData(res);
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, [whFilter, days]);

  useEffect(() => {
    if (!data) return;
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Bao cao Nhap Xuat Ton TT200',
              ['SKU', 'Tên phụ tùng', 'Kho', 'Giá vốn MAC', 'SL Đầu kỳ', 'Giá trị đầu', 'SL Nhập', 'Giá trị nhập', 'SL Xuất', 'Giá trị xuất', 'SL Cuối kỳ', 'Giá trị cuối'],
              (data.items || []).map((r) => [r.sku, r.name, r.warehouseCode, r.costPrice, r.openQty, r.openValue, r.qtyIn, r.inValue, r.qtyOut, r.outValue, r.closeQty, r.closeValue])
            )
          }
        >
          Xuất Excel S10/S11-DN
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'SO TONG HOP NHAP - XUAT - TON KHO (TT200 S10/S11-DN)',
              ['SKU', 'Tên phụ tùng', 'Đầu kỳ', 'Nhập', 'Xuất', 'Cuối kỳ', 'Giá trị cuối (MAC)'],
              (data.items || []).map((r) => [r.sku, r.name, r.openQty, `+${r.qtyIn}`, `-${r.qtyOut}`, r.closeQty, fmtMoney(r.closeValue)])
            )
          }
        >
          In PDF S10-DN
        </button>
      </>
    );
  }, [data]);

  const pag = usePagination(data?.items || [], 15);
  if (!data) return <div className="card muted">Đang tổng hợp sổ Nhập - Xuất - Tồn TT200...</div>;

  return (
    <>
      <div className="filter-bar">
        <div className="f-item" style={{ maxWidth: 220 }}>
          <label>Kho</label>
          <select value={whFilter} onChange={(e) => setWhFilter(e.target.value)}>
            <option value="">Tất cả kho</option>
            <option value="KHO-PT01">KHO-PT01</option>
            <option value="KHO-PT02">KHO-PT02</option>
            <option value="KHO-PT03">KHO-PT03</option>
          </select>
        </div>
        <div className="f-item" style={{ maxWidth: 200 }}>
          <label>Kỳ đối chiếu</label>
          <select value={days} onChange={(e) => setDays(Number(e.target.value))}>
            <option value={7}>7 ngày gần nhất</option>
            <option value={30}>30 ngày gần nhất</option>
            <option value={90}>90 ngày (Quý)</option>
          </select>
        </div>
      </div>

      <div className="kpi-grid">
        <div className="kpi"><div className="kpi-label">Giá trị Đầu kỳ</div><div className="kpi-val">{fmtMoney(data.totalOpenValue)}</div></div>
        <div className="kpi"><div className="kpi-label">Tổng Nhập trong kỳ</div><div className="kpi-val" style={{ color: 'var(--ok)' }}>+{fmtMoney(data.totalInValue)}</div></div>
        <div className="kpi"><div className="kpi-label">Tổng Xuất trong kỳ</div><div className="kpi-val" style={{ color: 'var(--warn)' }}>-{fmtMoney(data.totalOutValue)}</div></div>
        <div className="kpi"><div className="kpi-label">Giá trị Cuối kỳ (MAC)</div><div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtMoney(data.totalCloseValue)}</div></div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>SKU</th><th>Tên phụ tùng</th><th>Kho</th><th className="right">Giá vốn MAC</th>
                <th className="right">Đầu kỳ</th><th className="right">Nhập (+)</th><th className="right">Xuất (-)</th>
                <th className="right">Cuối kỳ</th><th className="right">Giá trị Cuối kỳ</th>
              </tr>
            </thead>
            <tbody>
              {pag.paged.map((r) => (
                <tr key={r.sku} className="clickable" onClick={() => onOpenPart(r.sku)}>
                  <td className="mono"><b>{r.sku}</b></td>
                  <td>{r.name}</td>
                  <td className="mono">{r.warehouseCode}</td>
                  <td className="right tnum">{fmtMoney(r.costPrice)}</td>
                  <td className="right tnum">{fmtNum(r.openQty)}</td>
                  <td className="right tnum" style={{ color: 'var(--ok)' }}>+{fmtNum(r.qtyIn)}</td>
                  <td className="right tnum" style={{ color: 'var(--warn)' }}>-{fmtNum(r.qtyOut)}</td>
                  <td className="right tnum"><b>{fmtNum(r.closeQty)}</b></td>
                  <td className="right tnum"><b>{fmtMoney(r.closeValue)}</b></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}

// ===== R5: DOANH THU B2B & CÔNG NỢ AR AGING =====
export function ReportB2BArPage({ setSubbarActions, flash }) {
  const [data, setData] = useState(null);

  async function load() {
    try {
      setData(await api('/api/v1/reports/b2b-ar'));
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, []);

  useEffect(() => {
    if (!data) return;
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Bao cao Doanh thu va Cong no B2B',
              ['Mã ĐL', 'Tên Đại lý', 'Hạng', 'Doanh thu đơn', 'Nợ hiện tại', 'Hạn mức', 'Sử dụng %', 'Tuổi nợ AR', 'Tín dụng'],
              (data.items || []).map((d) => [d.dealerCode, d.name, d.dealerTier, d.revenue, d.currentDebt, d.creditLimit, d.utilizationPct, d.agingBucket, d.creditStatus])
            )
          }
        >
          Xuất Excel Công nợ B2B
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'BAO CAO DOANH THU & CONG NO PHAI THU DAI LY B2B',
              ['Đại lý', 'Tên', 'Doanh thu', 'Nợ hiện tại', 'Hạn mức', 'Tuổi nợ', 'Trạng thái'],
              (data.items || []).map((d) => [d.dealerCode, d.name, fmtMoney(d.revenue), fmtMoney(d.currentDebt), fmtMoney(d.creditLimit), d.agingBucket, d.creditStatus])
            )
          }
        >
          In PDF Công nợ B2B
        </button>
      </>
    );
  }, [data]);

  const pag = usePagination(data?.items || [], 15);
  if (!data) return <div className="card muted">Đang phân tích doanh thu &amp; tuổi nợ B2B...</div>;

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi"><div className="kpi-label">Doanh thu thuần B2B (sau RMA)</div><div className="kpi-val" style={{ color: 'var(--brand)' }}>{fmtMoney(data.totalNetRevenue)}</div><div className="kpi-sub">Đã trừ hàng trả RMA: {fmtMoney(data.totalReturnsRefund)}</div></div>
        <div className="kpi"><div className="kpi-label">Tổng Công nợ Phải thu (AR)</div><div className="kpi-val">{fmtMoney(data.totalArDebt)}</div></div>
        <div className="kpi"><div className="kpi-label">Số ngày thu tiền (DSO)</div><div className="kpi-val">{data.dsoDays} ngày</div></div>
        <div className="kpi"><div className="kpi-label">Đại lý đang Khóa tín dụng</div><div className="kpi-val" style={{ color: 'var(--err)' }}>{data.blockedDealers} đại lý</div></div>
      </div>

      <div className="card">
        <div className="card-header"><h3 className="card-title">So sánh Công nợ AR theo Đại lý</h3></div>
        <SvgHorizontalBarChart
          data={(data.items || []).map((d) => ({
            label: `${d.dealerCode} — ${d.name} (${d.agingBucket})`,
            value: d.currentDebt,
            color: d.creditStatus === 'Blocked' ? '#dc2626' : d.creditStatus === 'Warning' ? '#d97706' : '#047857',
          }))}
          formatVal={(v) => fmtMoney(v)}
        />
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="table-wrap">
          <table>
            <thead>
              <tr><th>Mã ĐL</th><th>Tên Đại lý</th><th>Hạng</th><th className="right">Doanh thu B2B</th><th className="right">Nợ hiện tại / Hạn mức</th><th className="right">Sử dụng %</th><th>Tuổi nợ AR</th><th>Trạng thái</th></tr>
            </thead>
            <tbody>
              {pag.paged.map((d) => (
                <tr key={d.dealerCode}>
                  <td className="mono"><b>{d.dealerCode}</b></td>
                  <td>{d.name}</td>
                  <td><span className="badge info">{d.dealerTier}</span></td>
                  <td className="right tnum">{fmtMoney(d.revenue)}</td>
                  <td className="right tnum"><b>{fmtMoney(d.currentDebt)}</b> / {fmtMoney(d.creditLimit)}</td>
                  <td className="right tnum">{d.utilizationPct}%</td>
                  <td>{d.agingBucket}</td>
                  <td><StatusBadge status={d.creditStatus} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}

// ===== R6: HIỆU SUẤT NCC (OTIF), TIÊU HAO XƯỞNG, CORE & HAO HỤT KIỂM KÊ =====
export function ReportVendorWorkshopPage({ setSubbarActions, flash }) {
  const [data, setData] = useState(null);

  async function load() {
    try {
      setData(await api('/api/v1/reports/vendor-workshop'));
    } catch (e) {
      if (e.message !== 'AUTH_REQUIRED') flash(false, e.message);
    }
  }

  useEffect(() => {
    load();
  }, []);

  useEffect(() => {
    if (!data) return;
    setSubbarActions(
      <>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'xlsx',
              'Hieu suat NCC OTIF va Xac Core',
              ['Mã NCC', 'Tên Nhà cung cấp', 'Loại', 'Lead Time (ngày)', 'OTIF %', 'Điểm', 'Trạng thái'],
              (data.suppliers || []).map((s) => [s.code, s.name, s.supplierType, s.leadTimeDays, s.onTimeRate, s.ratingScore, s.status])
            )
          }
        >
          Xuất Excel NCC &amp; Xưởng
        </button>
        <button
          type="button"
          className="btn ghost sm"
          onClick={() =>
            exportCurrentTable(
              'pdf',
              'BAO CAO HIEU SUAT NCC OTIF, THU HOI CORE & HAO HUT KIEM KE',
              ['Mã NCC', 'Tên NCC', 'Loại', 'LeadTime', 'OTIF %', 'Điểm'],
              (data.suppliers || []).map((s) => [s.code, s.name, s.supplierType, `${s.leadTimeDays}d`, `${s.onTimeRate}%`, s.ratingScore])
            )
          }
        >
          In PDF Báo cáo
        </button>
      </>
    );
  }, [data]);

  const pag = usePagination(data?.suppliers || [], 15);
  if (!data) return <div className="card muted">Đang tổng hợp OTIF nhà cung cấp &amp; tỷ lệ thu hồi xác Core...</div>;

  return (
    <>
      <div className="kpi-grid">
        <div className="kpi"><div className="kpi-label">Vendor OTIF Bình quân</div><div className="kpi-val" style={{ color: 'var(--brand)' }}>{data.avgVendorOtifPct}%</div><div className="kpi-sub">Tỷ lệ lỗi IQC: {data.iqcDefectPct}% · Lệch 3-Way: {data.grn3WayBlockedCount}</div></div>
        <div className="kpi"><div className="kpi-label">Tỷ lệ Thu hồi Xác cũ (Core)</div><div className="kpi-val" style={{ color: 'var(--ok)' }}>{data.coreRecoveryRatePct}%</div><div className="kpi-sub">Tỷ lệ KTV trả phụ tùng thừa: {data.workshopReturnRatePct}%</div></div>
        <div className="kpi"><div className="kpi-label">Tổng Hao hụt Kiểm kê đã duyệt</div><div className="kpi-val" style={{ color: 'var(--warn)' }}>{fmtMoney(data.totalCycleShrinkageValue)}</div></div>
      </div>

      <div className="card" style={{ padding: 0 }}>
        <div className="card-header" style={{ padding: '14px 18px' }}><h3 className="card-title">Bảng điểm Hiệu suất Nhà cung cấp (Vendor Scorecard)</h3></div>
        <div className="table-wrap">
          <table>
            <thead><tr><th>Mã NCC</th><th>Tên Nhà cung cấp</th><th>Loại</th><th className="right">Lead-Time</th><th className="right">OTIF %</th><th className="right">Đánh giá</th><th>Trạng thái</th></tr></thead>
            <tbody>
              {pag.paged.map((s) => (
                <tr key={s.id}>
                  <td className="mono"><b>{s.code}</b></td>
                  <td>{s.name}</td>
                  <td><span className="badge primary">{s.supplierType}</span></td>
                  <td className="right tnum">{s.leadTimeDays} ngày</td>
                  <td className="right tnum"><b>{s.onTimeRate}%</b></td>
                  <td className="right tnum">★ {s.ratingScore}</td>
                  <td><StatusBadge status={s.status} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <PaginationBar {...pag} onPageChange={pag.setPage} onPageSizeChange={pag.setPageSize} />
      </div>
    </>
  );
}
