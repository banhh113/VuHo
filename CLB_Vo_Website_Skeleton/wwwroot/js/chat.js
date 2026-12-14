// Trợ lý FAQ (chat widget) — tách từ _Layout.cshtml.
// Nội dung người dùng và câu trả lời luôn đưa vào DOM bằng textContent (không dùng innerHTML).
document.addEventListener('DOMContentLoaded', function() {
    const toggle = document.getElementById('ai-chat-toggle');
    const win = document.getElementById('ai-chat-window');
    const close = document.getElementById('ai-chat-close');
    const input = document.getElementById('ai-chat-input');
    const send = document.getElementById('ai-chat-send');
    const messages = document.getElementById('ai-chat-messages');
    const suggestBox = document.getElementById('ai-chat-suggest');
    const clearBtn = document.getElementById('ai-chat-clear');
    const newChatBtn = document.getElementById('ai-chat-new');
    const humanBtn = document.getElementById('ai-chat-human');
    const backAiBtn = document.getElementById('ai-chat-back-ai');
    const backAiHeaderBtn = document.getElementById('ai-chat-back-ai-header');
    let humanMode = false;
    const historyKey = 'vh-ai-history-v2';
    const convKey = 'vh-ai-conv-v2';
    const history = [];
    let isSending = false;
    let loadedFromDb = false;
    let lastSeenAt = null;
    let syncBusy = false;
    const unreadDot = document.getElementById('ai-chat-unread-dot');
    function setUnreadDot(on) { if (unreadDot) unreadDot.hidden = !on; }
    let conversationId = null;
    try { conversationId = sessionStorage.getItem(convKey) || null; } catch (e) {}
    const pageContext = window.location.pathname || '/';
    // AUD-04: token antiforgery cho các POST JSON (đọc từ input ẩn do _ChatWidget render).
    const csrfToken = (document.querySelector('input[name="__RequestVerificationToken"]') || {}).value || '';
    function csrfHeaders(extra) {
        const h = Object.assign({}, extra || {});
        if (csrfToken) h['RequestVerificationToken'] = csrfToken;
        return h;
    }

    function escPush(role, text) { history.push({ role: role, text: text }); }
    function renderTurn(role, text, senderName) {
        const d = document.createElement('div');
        const cls = role === 'user' ? 'ai-msg-user' : role === 'staff' ? 'ai-msg-staff' : role === 'system' ? 'ai-msg-system' : 'ai-msg-bot';
        d.className = 'ai-msg ' + cls;
        if ((role === 'staff' || role === 'system') && senderName) {
            const who = document.createElement('small');
            who.style.display = 'block';
            who.style.opacity = '.75';
            who.style.marginBottom = '4px';
            who.textContent = senderName;
            d.appendChild(who);
        }
        d.appendChild(document.createTextNode(text));
        messages.appendChild(d);
        if (role === 'staff') setHumanMode(true);
        if (role === 'system' && /Quay lại AI|hỗ trợ trực tiếp đã kết thúc/i.test(text)) setHumanMode(false);
    }
    function setHumanMode(on) {
        humanMode = !!on;
        if (humanBtn) humanBtn.hidden = humanMode;
        if (backAiBtn) backAiBtn.hidden = !humanMode;
        if (backAiHeaderBtn) backAiHeaderBtn.hidden = !humanMode;
        if (suggestBox) suggestBox.style.display = humanMode ? 'none' : '';
        if (input) input.placeholder = humanMode ? 'Nhắn nhân viên CLB...' : 'Nhập câu hỏi...';
    }
    async function loadDbHistory() {
        if (loadedFromDb) return;
        loadedFromDb = true;
        try {
            const res = await fetch('/api/AIChat/history' + (conversationId ? ('?conversationId=' + encodeURIComponent(conversationId)) : ''), { headers: { 'Accept': 'application/json' } });
            if (!res.ok) return;
            const data = await res.json().catch(() => ({}));
            const msgs = data && data.messages;
            if (Array.isArray(msgs) && msgs.length) {
                history.length = 0;
                msgs.forEach(m => {
                    if (m && typeof m.text === 'string' && (m.role === 'user' || m.role === 'assistant' || m.role === 'staff' || m.role === 'system')) {
                        if (m.role === 'user' || m.role === 'assistant') escPush(m.role, m.text);
                    }
                });
                messages.replaceChildren();
                msgs.forEach(m => { if (m && typeof m.text === 'string') renderTurn(m.role, m.text, m.senderName); });
                messages.scrollTop = messages.scrollHeight;
                const last = msgs[msgs.length - 1];
                if (last && last.createdAt) lastSeenAt = last.createdAt;
            }
        } catch (e) { /* giữ lịch sử cục bộ nếu có */ }
    }

    async function syncNewMessages() {
        if (syncBusy || !loadedFromDb) return;
        syncBusy = true;
        try {
            const qs = new URLSearchParams();
            if (conversationId) qs.set('conversationId', conversationId);
            if (lastSeenAt) qs.set('after', lastSeenAt);
            const res = await fetch('/api/AIChat/sync?' + qs.toString(), { headers: { 'Accept': 'application/json' } });
            if (!res.ok) return;
            const data = await res.json().catch(() => ({}));
            if (data && data.conversationId && data.conversationId !== conversationId) {
                conversationId = data.conversationId;
                try { sessionStorage.setItem(convKey, conversationId); } catch (e) {}
            }
            const arr = data && Array.isArray(data.messages) ? data.messages : [];
            const isOpen = win.style.display !== 'none';
            arr.forEach(m => {
                if (m && typeof m.text === 'string') {
                    renderTurn(m.role, m.text, m.senderName);
                    if (m.createdAt) lastSeenAt = m.createdAt;
                }
            });
            if (arr.length && isOpen) messages.scrollTop = messages.scrollHeight;
            if (data && data.mode) setHumanMode(data.mode === 'human');
            setUnreadDot(!isOpen && data && data.staffUnread > 0);
        } catch (e) { /* giữ nguyên */ }
        finally { syncBusy = false; }
    }

    // Mobile: khóa cuộn nền + giữ ô nhập nổi trên bàn phím (desktop không đổi)
    const isMobileChat = () => window.matchMedia('(max-width: 768px)').matches;
    function applyKeyboardLift() {
        if (!isMobileChat()) { win.style.setProperty('--ai-chat-bottom', '0px'); return; }
        const vv = window.visualViewport;
        const lift = vv ? Math.max(0, window.innerHeight - vv.height - (vv.offsetTop || 0)) : 0;
        win.style.setProperty('--ai-chat-bottom', lift + 'px');
        messages.scrollTop = messages.scrollHeight;
    }

    function setOpen(open) {
        win.style.display = open ? 'flex' : 'none';
        document.body.classList.toggle('chat-open', open && isMobileChat());
        if (open) { setUnreadDot(false); loadDbHistory().then(syncNewMessages); requestAnimationFrame(applyKeyboardLift); }
        else { win.style.setProperty('--ai-chat-bottom', '0px'); }
        toggle.setAttribute('aria-expanded', open ? 'true' : 'false');
        if (open) input.focus(); else toggle.focus();
    }
    if (window.visualViewport) {
        window.visualViewport.addEventListener('resize', applyKeyboardLift);
        window.visualViewport.addEventListener('scroll', applyKeyboardLift);
    }
    toggle.addEventListener('click', () => setOpen(win.style.display === 'none'));
    close.addEventListener('click', () => setOpen(false));
    win.addEventListener('keydown', (e) => { if (e.key === 'Escape') setOpen(false); });

    async function sendMessage() {
        const text = input.value.trim();
        if (!text || isSending) return;
        isSending = true;
        send.disabled = true;

        // Tạo DOM element an toàn chống XSS thay vì innerHTML
        const userMsgDiv = document.createElement('div');
        userMsgDiv.className = 'ai-msg ai-msg-user';
        userMsgDiv.textContent = text;
        messages.appendChild(userMsgDiv);

        input.value = '';
        messages.scrollTop = messages.scrollHeight;

        const typingId = 'typing-' + Date.now();
        const typingDiv = document.createElement('div');
        typingDiv.className = 'ai-msg ai-msg-bot';
        typingDiv.id = typingId;
        typingDiv.textContent = 'Đang suy nghĩ...';
        messages.appendChild(typingDiv);
        messages.scrollTop = messages.scrollHeight;

        try {
            const res = await fetch('/api/AIChat/ask', {
                method: 'POST',
                headers: csrfHeaders({ 'Content-Type': 'application/json' }),
                body: JSON.stringify({ message: text, history: history.slice(-8), pageContext: pageContext, conversationId: conversationId })
            });
            const data = await res.json();
            if (data && data.conversationId) { conversationId = data.conversationId; try { sessionStorage.setItem(convKey, conversationId); } catch (e) {} }

            const elTyping = document.getElementById(typingId);
            if (elTyping) elTyping.remove();
            
            const reply = typeof data.reply === 'string' ? data.reply : 'Mình chưa có câu trả lời phù hợp. Bạn thử hỏi lại nhé.';
            if (data && data.mode === 'human') {
                setHumanMode(true);
                const sysDiv = document.createElement('div');
                sysDiv.className = 'ai-msg ai-msg-system';
                sysDiv.textContent = reply;
                messages.appendChild(sysDiv);
            } else {
                const botMsgDiv = document.createElement('div');
                botMsgDiv.className = 'ai-msg ai-msg-bot';
                botMsgDiv.textContent = reply;
                messages.appendChild(botMsgDiv);
            }
            if (res.ok) {
                history.push(
                    { role: 'user', text: text },
                    { role: 'assistant', text: reply }
                );
                if (!loadedFromDb && history.length > 40) history.splice(0, history.length - 40);
            }
        } catch (e) {
            const elTyping = document.getElementById(typingId);
            if (elTyping) elTyping.remove();
            
            const errDiv = document.createElement('div');
            errDiv.className = 'ai-msg ai-msg-bot';
            errDiv.style.color = 'var(--red)';
            errDiv.textContent = 'Lỗi kết nối. Vui lòng thử lại sau.';
            messages.appendChild(errDiv);
        } finally {
            isSending = false;
            send.disabled = false;
        }
        messages.scrollTop = messages.scrollHeight;
    }

    send.addEventListener('click', sendMessage);
    if (suggestBox) {
        suggestBox.addEventListener('click', (e) => {
            const btn = e.target.closest('[data-ai-q]');
            if (!btn || isSending) return;
            input.value = btn.getAttribute('data-ai-q') || '';
            sendMessage();
        });
    }
    async function postHumanAction(url) {
        const res = await fetch(url, {
            method: 'POST',
            headers: csrfHeaders({ 'Content-Type': 'application/json' }),
            body: JSON.stringify({ conversationId: conversationId, pageContext: pageContext })
        });
        const data = await res.json().catch(() => ({}));
        if (data && data.conversationId) {
            conversationId = data.conversationId;
            try { sessionStorage.setItem(convKey, conversationId); } catch (e) {}
        }
        return data && typeof data.reply === 'string' ? data.reply : null;
    }
    if (humanBtn) {
        humanBtn.addEventListener('click', async () => {
            if (isSending) return;
            isSending = true; send.disabled = true;
            try {
                const reply = await postHumanAction('/api/AIChat/human');
                if (reply) { setHumanMode(true); renderTurn('system', reply, 'Hệ thống'); messages.scrollTop = messages.scrollHeight; }
            } catch (e) { /* giữ nguyên trạng thái */ }
            finally { isSending = false; send.disabled = false; }
        });
    }
    async function backToAi() {
        if (!conversationId) { setHumanMode(false); return; }
        isSending = true; send.disabled = true;
        try {
            const reply = await postHumanAction('/api/AIChat/back-to-ai');
            if (reply) {
                setHumanMode(false);
                renderTurn('system', reply, 'Hệ thống');
                messages.scrollTop = messages.scrollHeight;
            }
        } catch (e) { /* giữ nguyên trạng thái */ }
        finally { isSending = false; send.disabled = false; }
    }
    if (backAiBtn) {
        backAiBtn.addEventListener('click', async () => {
            if (isSending) return;
            await backToAi();
        });
    }
    if (backAiHeaderBtn) {
        backAiHeaderBtn.addEventListener('click', async () => {
            if (isSending) return;
            await backToAi();
        });
    }
    async function startNewConversation() {
            try {
                await fetch('/api/AIChat/clear', {
                    method: 'POST',
                    headers: csrfHeaders({ 'Content-Type': 'application/json' }),
                    body: JSON.stringify({ conversationId: conversationId, pageContext: pageContext })
                }).then(r => r.ok ? r.json() : null).then(data => {
                    if (data && data.conversationId) {
                        conversationId = data.conversationId;
                        try { sessionStorage.setItem(convKey, conversationId); } catch (e) {}
                    }
                }).catch(() => {});
            } catch (e) {}
            history.length = 0;
            try { sessionStorage.removeItem(convKey); sessionStorage.removeItem(historyKey); } catch (e) {}
            messages.replaceChildren();
            setHumanMode(false);
            messages.appendChild((() => { const d = document.createElement('div'); d.className = 'ai-msg ai-msg-bot'; d.textContent = 'Xin chào! Tôi có thể giúp gì cho bạn về CLB Vũ Hổ?'; return d; })());
            if (suggestBox) suggestBox.style.display = '';
    }
    if (clearBtn) {
        clearBtn.addEventListener('click', startNewConversation);
    }
    if (newChatBtn) {
        newChatBtn.addEventListener('click', startNewConversation);
    }
    input.addEventListener('keypress', (e) => { if (e.key === 'Enter') sendMessage(); });
    setInterval(syncNewMessages, 15000);
});
    
