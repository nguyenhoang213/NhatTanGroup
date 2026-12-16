let dailySalesDate, dailySalesChart, dailySalesRequest = 0;

function dailySalesPanel() {
    dailySalesDate ||= cfg.today;
    return panel('Doanh thu và số phòng bán theo cơ sở',
        'Mỗi cơ sở có 2 cột: doanh thu và số lượt phòng bán, chia theo loại hình thuê.',
        `<div class="daily-sales-controls"><label>Ngày xem <input type="date" id="daily-sales-date" min="${cfg.historyStart}" max="${cfg.today}" value="${dailySalesDate}"></label>
        <div><button class="button" id="daily-sales-prev" aria-label="Ngày trước">←</button> <button class="button" id="daily-sales-today">Hôm nay</button> <button class="button" id="daily-sales-next" aria-label="Ngày sau">→</button></div>
        <span class="hint" id="daily-sales-range"></span></div>
        <div class="daily-sales-legend"><span><i style="background:#dc2626"></i>Doanh thu</span><span><i style="background:#41668a"></i>Nghỉ giờ</span><span><i style="background:#7e9fb9"></i>Qua đêm</span><span><i style="background:#c0d0de"></i>Ngày đêm</span></div>
        <div id="daily-sales-result" aria-live="polite"><div class="loading">Đang tải báo cáo ngày…</div></div>
        <p class="table-note">Trục trái: doanh thu (VND). Trục phải: số phòng bán (lượt). Một phòng có thể bán nhiều lượt trong ngày. Doanh thu gồm phòng và dịch vụ.</p>`);
}

function bindDailySales() {
    const input = $('#daily-sales-date');
    if (!input) return;
    input.onchange = () => { dailySalesDate = input.value; loadDailySales(); };
    $('#daily-sales-prev').onclick = () => { dailySalesDate = add(dailySalesDate, -1); input.value = dailySalesDate; loadDailySales(); };
    $('#daily-sales-next').onclick = () => { dailySalesDate = add(dailySalesDate, 1); input.value = dailySalesDate; loadDailySales(); };
    $('#daily-sales-today').onclick = () => { dailySalesDate = cfg.today; input.value = dailySalesDate; loadDailySales(); };
    loadDailySales();
}

async function loadDailySales() {
    const target = $('#daily-sales-result');
    if (!target) return;
    const request = ++dailySalesRequest, currentGeneration = generation;
    if (dailySalesChart) {
        charts = charts.filter(chart => chart !== dailySalesChart);
        if (dailySalesChart.canvas) dailySalesChart.destroy();
        dailySalesChart = null;
    }
    if (!dailySalesDate || dailySalesDate < cfg.historyStart || dailySalesDate > cfg.today) {
        target.innerHTML = '<div class="empty">Chọn ngày trong khoảng lịch sử dữ liệu mô phỏng.</div>';
        target.setAttribute('aria-busy', 'false');
        return;
    }
    target.setAttribute('aria-busy', 'true');
    target.innerHTML = '<div class="loading">Đang tải báo cáo ngày…</div>';
    $('#daily-sales-prev').disabled = dailySalesDate <= cfg.historyStart;
    $('#daily-sales-next').disabled = dailySalesDate >= cfg.today;
    $('#daily-sales-range').textContent = display(dailySalesDate) + ' · ' + data.hotels.length + ' cơ sở';
    try {
        const report = await api('/api/daily-sales?' + new URLSearchParams({ date: dailySalesDate, hotels: data.query.hotels.join(',') }));
        if (request !== dailySalesRequest || currentGeneration !== generation || !target.isConnected) return;
        if (!report.hotels.some(h => h.revenue != null || h.totalRentals != null)) {
            target.innerHTML = '<div class="empty">Không có dữ liệu cho ngày và cơ sở đã chọn.</div>';
            return;
        }
        const hotels = report.hotels;
        target.innerHTML = `<div class="daily-chart-scroll"><div class="daily-chart-area" style="min-width:${Math.max(550, hotels.length * 115)}px"><canvas id="daily-sales-chart" role="img" aria-label="Biểu đồ doanh thu và số phòng bán theo từng cơ sở"></canvas></div></div>
            <details class="daily-sales-details"><summary>Xem bảng số liệu ngày ${display(report.date)}</summary><div class="table-wrap"><table><thead><tr><th>Cơ sở</th><th>Doanh thu (VND)</th><th>Nghỉ giờ</th><th>Qua đêm</th><th>Ngày đêm</th><th>Tổng lượt phòng</th></tr></thead><tbody>${hotels.map(h => `<tr><td>${esc(h.hotelName)}</td><td><b>${money(h.revenue)}</b></td><td>${money(h.hourly)}</td><td>${money(h.overnight)}</td><td>${money(h.fullDay)}</td><td><b>${money(h.totalRentals)}</b></td></tr>`).join('')}</tbody></table></div></details>`;
        dailySalesChart = new Chart($('#daily-sales-chart'), {
            type: 'bar',
            data: {
                labels: hotels.map(h => h.hotelName),
                datasets: [
                    { label: 'Doanh thu', data: hotels.map(h => h.revenue), yAxisID: 'revenue', stack: 'revenue', backgroundColor: '#dc2626', borderRadius: 3 },
                    { label: 'Nghỉ giờ', data: hotels.map(h => h.hourly), yAxisID: 'rooms', stack: 'rooms', backgroundColor: '#41668a' },
                    { label: 'Qua đêm', data: hotels.map(h => h.overnight), yAxisID: 'rooms', stack: 'rooms', backgroundColor: '#7e9fb9' },
                    { label: 'Ngày đêm', data: hotels.map(h => h.fullDay), yAxisID: 'rooms', stack: 'rooms', backgroundColor: '#c0d0de', borderRadius: { topLeft: 3, topRight: 3 } }
                ]
            },
            options: {
                responsive: true, maintainAspectRatio: false,
                layout: { padding: { top: 24 } },
                interaction: { mode: 'index', intersect: false },
                datasets: { bar: { categoryPercentage: .7, barPercentage: .85, maxBarThickness: 36 } },
                scales: {
                    x: { stacked: true, grid: { display: false }, border: { display: false }, ticks: { autoSkip: false, maxRotation: 0 } },
                    revenue: { type: 'linear', position: 'left', beginAtZero: true, stacked: true, title: { display: true, text: 'Doanh thu (VND)' }, border: { display: false }, grid: { color: '#f0f2f5' }, ticks: { maxTicksLimit: 6, callback: v => short(v) } },
                    rooms: { type: 'linear', position: 'right', beginAtZero: true, stacked: true, title: { display: true, text: 'Số phòng bán (lượt)' }, border: { display: false }, grid: { drawOnChartArea: false }, ticks: { precision: 0, maxTicksLimit: 6 } }
                },
                plugins: { legend: { display: false }, tooltip: { callbacks: {
                    title: items => items[0]?.label + ' · ' + display(report.date),
                    label: c => c.dataset.label + ': ' + money(c.parsed.y) + (c.dataset.yAxisID === 'revenue' ? ' VND' : ' lượt'),
                    afterBody: items => 'Tổng phòng bán: ' + money(hotels[items[0].dataIndex].totalRentals) + ' lượt'
                } } }
            },
            plugins: [{ id: 'dailySalesTotals', afterDatasetsDraw(chart) {
                const ctx = chart.ctx;
                ctx.save(); ctx.font = '11px Arial'; ctx.textAlign = 'center'; ctx.fillStyle = '#526173';
                hotels.forEach((h, i) => {
                    for (const [dataset, value, text] of [[0, h.revenue, short(h.revenue)], [3, h.totalRentals, money(h.totalRentals) + ' lượt']]) {
                        const bar = chart.getDatasetMeta(dataset).data[i];
                        if (value != null && bar) ctx.fillText(text, bar.x, bar.y - 8);
                    }
                });
                ctx.restore();
            } }]
        });
        charts.push(dailySalesChart);
    } catch (error) {
        if (request !== dailySalesRequest || currentGeneration !== generation || !target.isConnected) return;
        target.innerHTML = `<div class="empty">${esc(error.message)}<br><br><button class="button" id="daily-sales-retry">Thử lại</button></div>`;
        $('#daily-sales-retry').onclick = loadDailySales;
    } finally {
        if (request === dailySalesRequest && target.isConnected) target.setAttribute('aria-busy', 'false');
    }
}
