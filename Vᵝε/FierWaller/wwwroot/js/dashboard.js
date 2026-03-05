// ===========================================
// FierWaller Monitor - Dashboard JavaScript
// ===========================================

let eventSource = null;
let isPaused = false;
let startTime = null;
let currentMode = 'passive';

document.addEventListener('DOMContentLoaded', function() {
    initializeControls();
    initializeStream();
    loadInitialData();
    startLiveTimer();
});

function initializeControls() {
    // Mode selection
    document.querySelectorAll('input[name="monitorMode"]').forEach(radio => {
        radio.addEventListener('change', function() {
            currentMode = this.value;
            updateModeUI();
        });
    });

    // Start button
    document.getElementById('btnStart')?.addEventListener('click', async function() {
        try {
            this.disabled = true;
            this.innerHTML = '<span class="spinner-border spinner-border-sm me-1"></span> جاري البدء...';
            
            const result = await FierWaller.api.post('/api/proxy/start', { 
                mode: currentMode,
                setSystemProxy: false // لا نعيّن Proxy النظام تلقائياً
            });
            
            if (result.success) {
                FierWaller.showToast(result.message, 'success');
                updateProxyState(true, result.mode);
                startTime = new Date();
            }
        } catch (error) {
            FierWaller.showToast('فشل بدء المراقبة: ' + error.message, 'error');
        } finally {
            this.disabled = false;
            this.innerHTML = '<i class="bi bi-play-fill me-1"></i> بدء المراقبة';
        }
    });

    // Stop button
    document.getElementById('btnStop')?.addEventListener('click', async function() {
        try {
            const result = await FierWaller.api.post('/api/proxy/stop');
            if (result.success) {
                FierWaller.showToast('تم إيقاف المراقبة', 'info');
                updateProxyState(false);
            }
        } catch (error) {
            FierWaller.showToast('فشل إيقاف المراقبة: ' + error.message, 'error');
        }
    });

    // Clear button
    document.getElementById('btnClear')?.addEventListener('click', async function() {
        if (!confirm('هل أنت متأكد من مسح جميع السجلات؟')) return;
        
        try {
            await FierWaller.api.delete('/api/proxy/logs');
            FierWaller.showToast('تم مسح السجلات', 'success');
            clearTable();
            updateStatistics({ totalRequests: 0, successfulRequests: 0, failedRequests: 0, averageResponseTime: 0, totalDataTransferred: 0 });
        } catch (error) {
            FierWaller.showToast('فشل مسح السجلات: ' + error.message, 'error');
        }
    });

    // Pause stream button
    document.getElementById('btnPauseStream')?.addEventListener('click', function() {
        isPaused = !isPaused;
        this.innerHTML = isPaused 
            ? '<i class="bi bi-play-fill"></i>' 
            : '<i class="bi bi-pause-fill"></i>';
        this.title = isPaused ? 'استئناف' : 'إيقاف مؤقت';
    });

    // Search input
    document.getElementById('searchInput')?.addEventListener('input', function(e) {
        filterTable(e.target.value);
    });
}

function updateModeUI() {
    const modeStatus = document.getElementById('modeStatus');
    const modeAlert = document.getElementById('modeAlert');
    const activeModeWarning = document.getElementById('activeModeWarning');

    if (currentMode === 'passive') {
        modeStatus.textContent = 'سلبي (لا يؤثر على اتصال الإنترنت)';
        modeAlert.className = 'alert alert-info d-flex align-items-center mb-4';
        activeModeWarning.classList.add('d-none');
    } else {
        modeStatus.textContent = 'نشط (Proxy - يتطلب تكوين يدوي)';
        modeAlert.className = 'alert alert-warning d-flex align-items-center mb-4';
        activeModeWarning.classList.remove('d-none');
    }
}

function initializeStream() {
    if (eventSource) {
        eventSource.close();
    }

    eventSource = new EventSource('/api/proxy/stream');
    
    eventSource.onopen = function() {
        FierWaller.updateConnectionStatus(true);
    };

    eventSource.onmessage = function(event) {
        if (isPaused) return;
        
        try {
            const data = JSON.parse(event.data);
            
            if (data.type === 'status') {
                updateProxyState(data.isRunning, data.mode);
                document.getElementById('totalRequests').textContent = data.logsCount;
            } else {
                addRequestToTable(data);
                updateStatisticsFromRequest(data);
            }
        } catch (error) {
            console.error('Failed to parse stream data:', error);
        }
    };

    eventSource.onerror = function() {
        FierWaller.updateConnectionStatus(false);
        setTimeout(initializeStream, 5000);
    };
}

async function loadInitialData() {
    try {
        // Load existing logs
        const logsResult = await FierWaller.api.get('/api/proxy/logs?take=50');
        if (logsResult.data && logsResult.data.length > 0) {
            logsResult.data.reverse().forEach(log => addRequestToTable(log, false));
            document.getElementById('emptyState')?.classList.add('d-none');
        }

        // Load statistics
        const stats = await FierWaller.api.get('/api/proxy/statistics');
        updateStatistics(stats);

        // Check status
        const status = await FierWaller.api.get('/api/proxy/status');
        updateProxyState(status.isRunning, status.mode);
        if (status.isRunning) {
            startTime = new Date();
        }
    } catch (error) {
        console.error('Failed to load initial data:', error);
    }
}

function addRequestToTable(data, animate = true) {
    const table = document.getElementById('trafficTable');
    const emptyState = document.getElementById('emptyState');
    
    if (!table) return;

    emptyState?.classList.add('d-none');

    const row = document.createElement('tr');
    row.setAttribute('data-id', data.id);
    if (animate) {
        row.classList.add('new-row');
    }

    row.innerHTML = `
        <td>${FierWaller.formatTime(data.timestamp)}</td>
        <td><span class="method-badge ${(data.method || 'tcp').toLowerCase()}">${data.method || 'TCP'}</span></td>
        <td class="url-cell" title="${data.url || data.host}">${FierWaller.truncateUrl(data.url || data.host)}</td>
        <td><span class="status-badge ${data.statusColor || 'success'}">${data.statusCode || data.statusDescription || '-'}</span></td>
        <td>${FierWaller.formatBytes((data.requestSize || 0) + (data.responseSize || 0))}</td>
        <td>${data.duration ? data.duration.toFixed(0) + ' ms' : '-'}</td>
        <td>
            <button class="btn btn-sm btn-outline-primary" onclick="showRequestDetails('${data.id}')">
                <i class="bi bi-eye"></i>
            </button>
        </td>
    `;

    table.insertBefore(row, table.firstChild);

    while (table.children.length > 100) {
        table.removeChild(table.lastChild);
    }
}

async function showRequestDetails(id) {
    try {
        const data = await FierWaller.api.get(`/api/proxy/logs/${id}`);
        
        const generalInfo = document.getElementById('generalInfo');
        if (generalInfo) {
            generalInfo.innerHTML = `
                <div class="detail-item">
                    <div class="detail-label">الرابط</div>
                    <div class="detail-value">${data.url || '-'}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">النوع</div>
                    <div class="detail-value"><span class="method-badge ${(data.method || 'tcp').toLowerCase()}">${data.method || 'TCP'}</span></div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">الحالة</div>
                    <div class="detail-value">${data.statusCode || '-'} ${data.statusDescription || ''}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">المضيف</div>
                    <div class="detail-value">${data.host || '-'}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">البروتوكول</div>
                    <div class="detail-value">${data.isHttps ? 'HTTPS' : 'HTTP'} ${data.protocol || ''}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">المدة</div>
                    <div class="detail-value">${data.duration ? data.duration.toFixed(2) + ' ms' : '-'}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">حجم الطلب</div>
                    <div class="detail-value">${FierWaller.formatBytes(data.requestSize || 0)}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">حجم الرد</div>
                    <div class="detail-value">${FierWaller.formatBytes(data.responseSize || 0)}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">نوع المحتوى</div>
                    <div class="detail-value">${data.contentType || '-'}</div>
                </div>
                <div class="detail-item">
                    <div class="detail-label">الوقت</div>
                    <div class="detail-value">${FierWaller.formatDate(data.timestamp)}</div>
                </div>
            `;
        }

        document.getElementById('requestHeaders').textContent = formatHeaders(data.requestHeaders);
        document.getElementById('responseHeaders').textContent = formatHeaders(data.responseHeaders);
        document.getElementById('requestBody').textContent = formatBody(data.requestBody);
        document.getElementById('responseBody').textContent = formatBody(data.responseBody);

        window.currentRequestData = data;

        const modal = new bootstrap.Modal(document.getElementById('requestModal'));
        modal.show();
    } catch (error) {
        FierWaller.showToast('فشل تحميل تفاصيل الاتصال', 'error');
    }
}

function formatHeaders(headers) {
    if (!headers || Object.keys(headers).length === 0) {
        return 'لا توجد رؤوس';
    }
    return Object.entries(headers).map(([key, value]) => `${key}: ${value}`).join('\n');
}

function formatBody(body) {
    if (!body) return 'لا يوجد محتوى';
    
    try {
        const parsed = JSON.parse(body);
        return JSON.stringify(parsed, null, 2);
    } catch {
        return body;
    }
}

document.getElementById('btnCopyDetails')?.addEventListener('click', function() {
    if (window.currentRequestData) {
        const text = JSON.stringify(window.currentRequestData, null, 2);
        navigator.clipboard.writeText(text).then(() => {
            FierWaller.showToast('تم نسخ التفاصيل', 'success');
        });
    }
});

function updateProxyState(isRunning, mode) {
    const btnStart = document.getElementById('btnStart');
    const btnStop = document.getElementById('btnStop');
    const proxyStatus = document.getElementById('proxyStatus');
    
    // Update mode radio buttons
    if (mode) {
        currentMode = mode;
        const radio = document.getElementById(mode === 'passive' ? 'modePassive' : 'modeActive');
        if (radio) radio.checked = true;
        updateModeUI();
    }

    if (isRunning) {
        btnStart?.classList.add('d-none');
        btnStop?.classList.remove('d-none');
        if (proxyStatus) proxyStatus.textContent = 'نشط';
        
        const statCard = document.querySelector('.stat-card');
        statCard?.classList.remove('stopped');
        statCard?.classList.add('running');
        
        const indicator = document.querySelector('.stat-indicator');
        indicator?.classList.add('pulse');

        // Disable mode selection while running
        document.querySelectorAll('input[name="monitorMode"]').forEach(r => r.disabled = true);
    } else {
        btnStart?.classList.remove('d-none');
        btnStop?.classList.add('d-none');
        if (proxyStatus) proxyStatus.textContent = 'متوقف';
        
        const statCard = document.querySelector('.stat-card');
        statCard?.classList.remove('running');
        statCard?.classList.add('stopped');
        
        const indicator = document.querySelector('.stat-indicator');
        indicator?.classList.remove('pulse');

        // Enable mode selection when stopped
        document.querySelectorAll('input[name="monitorMode"]').forEach(r => r.disabled = false);
    }

    FierWaller.updateSidebarStatus(isRunning);
}

function updateStatistics(stats) {
    document.getElementById('totalRequests').textContent = stats.totalRequests;
    document.getElementById('successRequests').textContent = stats.successfulRequests;
    document.getElementById('failedRequests').textContent = stats.failedRequests;
    document.getElementById('avgResponseTime').textContent = stats.averageResponseTime.toFixed(2) + ' ms';
    document.getElementById('totalData').textContent = FierWaller.formatBytes(stats.totalDataTransferred);
}

function updateStatisticsFromRequest(data) {
    const totalEl = document.getElementById('totalRequests');
    if (totalEl) {
        totalEl.textContent = parseInt(totalEl.textContent) + 1;
    }

    if (data.statusCode >= 200 && data.statusCode < 400) {
        const successEl = document.getElementById('successRequests');
        if (successEl) {
            successEl.textContent = parseInt(successEl.textContent) + 1;
        }
    } else if (data.statusCode >= 400) {
        const failedEl = document.getElementById('failedRequests');
        if (failedEl) {
            failedEl.textContent = parseInt(failedEl.textContent) + 1;
        }
    }
}

function clearTable() {
    const table = document.getElementById('trafficTable');
    if (table) {
        table.innerHTML = '';
    }
    document.getElementById('emptyState')?.classList.remove('d-none');
}

function filterTable(searchTerm) {
    const rows = document.querySelectorAll('#trafficTable tr');
    const term = searchTerm.toLowerCase();

    rows.forEach(row => {
        const url = row.querySelector('.url-cell')?.textContent.toLowerCase() || '';
        const method = row.querySelector('.method-badge')?.textContent.toLowerCase() || '';
        
        if (url.includes(term) || method.includes(term)) {
            row.style.display = '';
        } else {
            row.style.display = 'none';
        }
    });
}

function startLiveTimer() {
    setInterval(() => {
        const liveTime = document.getElementById('liveTime');
        if (liveTime && startTime) {
            const diff = new Date() - startTime;
            const hours = Math.floor(diff / 3600000);
            const minutes = Math.floor((diff % 3600000) / 60000);
            const seconds = Math.floor((diff % 60000) / 1000);
            liveTime.textContent = `${hours.toString().padStart(2, '0')}:${minutes.toString().padStart(2, '0')}:${seconds.toString().padStart(2, '0')}`;
        }
    }, 1000);
}

window.addEventListener('beforeunload', function() {
    if (eventSource) {
        eventSource.close();
    }
});