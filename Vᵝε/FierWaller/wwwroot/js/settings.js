// ===========================================
// FierWaller Monitor - Settings Page JavaScript
// ===========================================

document.addEventListener('DOMContentLoaded', function() {
    initializeControls();
});

function initializeControls() {
    // Add domain button
    document.getElementById('btnAddDomain')?.addEventListener('click', addDomainInput);

    // Remove domain buttons (delegated)
    document.getElementById('domainsList')?.addEventListener('click', function(e) {
        if (e.target.closest('.btn-remove-domain')) {
            e.target.closest('.domain-item').remove();
        }
    });

    // Template buttons
    document.querySelectorAll('.template-btn').forEach(btn => {
        btn.addEventListener('click', function() {
            const domains = this.dataset.domains;
            applyTemplate(domains);
        });
    });

    // Save settings
    document.getElementById('btnSaveSettings')?.addEventListener('click', saveSettings);

    // Reset settings
    document.getElementById('btnResetSettings')?.addEventListener('click', resetSettings);
}

function addDomainInput(value = '') {
    const domainsList = document.getElementById('domainsList');
    if (!domainsList) return;

    const domainItem = document.createElement('div');
    domainItem.className = 'domain-item d-flex align-items-center mb-2';
    domainItem.innerHTML = `
        <input type="text" class="form-control form-control-sm domain-input" value="${value}" placeholder="مثال: example.com">
        <button class="btn btn-sm btn-outline-danger ms-2 btn-remove-domain">
            <i class="bi bi-x"></i>
        </button>
    `;
    
    domainsList.appendChild(domainItem);
    
    // Focus on new input
    domainItem.querySelector('input').focus();
}

function applyTemplate(domainsString) {
    const domainsList = document.getElementById('domainsList');
    if (!domainsList) return;

    // Clear existing
    domainsList.innerHTML = '';

    // Add template domains
    if (domainsString) {
        const domains = domainsString.split(',');
        domains.forEach(domain => {
            addDomainInput(domain.trim());
        });
    }

    FierWaller.showToast('تم تطبيق القالب', 'success');
}

async function saveSettings() {
    const btn = document.getElementById('btnSaveSettings');
    const originalHtml = btn.innerHTML;
    
    try {
        btn.disabled = true;
        btn.innerHTML = '<span class="spinner-border spinner-border-sm me-1"></span> جاري الحفظ...';

        // Gather settings
        const settings = {
            proxyPort: parseInt(document.getElementById('proxyPort')?.value) || 8888,
            decryptHttps: document.getElementById('decryptHttps')?.checked ?? true,
            captureRequestBody: document.getElementById('captureRequestBody')?.checked ?? true,
            captureResponseBody: document.getElementById('captureResponseBody')?.checked ?? true,
            maxBodySize: (parseInt(document.getElementById('maxBodySize')?.value) || 1024) * 1024,
            maxLogsCount: parseInt(document.getElementById('maxLogsCount')?.value) || 1000,
            allowedDomains: getDomainsFromInputs()
        };

        // Validate
        if (settings.proxyPort < 1024 || settings.proxyPort > 65535) {
            FierWaller.showToast('رقم المنفذ يجب أن يكون بين 1024 و 65535', 'error');
            return;
        }

        // Send to server
        const result = await FierWaller.api.put('/api/proxy/settings', settings);
        
        if (result.success) {
            FierWaller.showToast('تم حفظ الإعدادات بنجاح', 'success');
        }
    } catch (error) {
        FierWaller.showToast('فشل حفظ الإعدادات: ' + error.message, 'error');
    } finally {
        btn.disabled = false;
        btn.innerHTML = originalHtml;
    }
}

function getDomainsFromInputs() {
    const inputs = document.querySelectorAll('.domain-input');
    const domains = [];
    
    inputs.forEach(input => {
        const value = input.value.trim();
        if (value) {
            domains.push(value);
        }
    });
    
    return domains;
}

function resetSettings() {
    if (!confirm('هل أنت متأكد من استعادة الإعدادات الافتراضية؟')) return;

    // Reset form values
    document.getElementById('proxyPort').value = 8888;
    document.getElementById('decryptHttps').checked = true;
    document.getElementById('captureRequestBody').checked = true;
    document.getElementById('captureResponseBody').checked = true;
    document.getElementById('maxBodySize').value = 1024;
    document.getElementById('maxLogsCount').value = 1000;

    // Reset domains to default
    applyTemplate('github.com,api.github.com,github.dev,windows.net,visualstudio.com,microsoft.com');

    FierWaller.showToast('تم استعادة الإعدادات الافتراضية', 'success');
}