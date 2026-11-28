// Trợ lý FAQ (chat widget) — tách từ _Layout.cshtml.
// Nội dung người dùng và câu trả lời luôn đưa vào DOM bằng textContent (không dùng innerHTML).
document.addEventListener('DOMContentLoaded', function() {
    const toggle = document.getElementById('ai-chat-toggle');
    const win = document.getElementById('ai-chat-window');
    const close = document.getElementById('ai-chat-close');
    const input = document.getElementById('ai-chat-input');
    const send = document.getElementById('ai-chat-send');
    const messages = document.getElementById('ai-chat-messages');

    function setOpen(open) {
        win.style.display = open ? 'flex' : 'none';
        toggle.setAttribute('aria-expanded', open ? 'true' : 'false');
        if (open) input.focus(); else toggle.focus();
    }
    toggle.addEventListener('click', () => setOpen(win.style.display === 'none'));
    close.addEventListener('click', () => setOpen(false));
    win.addEventListener('keydown', (e) => { if (e.key === 'Escape') setOpen(false); });

    async function sendMessage() {
        const text = input.value.trim();
        if (!text) return;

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
        typingDiv.textContent = '...';
        messages.appendChild(typingDiv);
        messages.scrollTop = messages.scrollHeight;

        try {
            const res = await fetch('/api/AIChat/ask', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ message: text })
            });
            const data = await res.json();
            
            const elTyping = document.getElementById(typingId);
            if (elTyping) elTyping.remove();
            
            const botMsgDiv = document.createElement('div');
            botMsgDiv.className = 'ai-msg ai-msg-bot';
            botMsgDiv.textContent = data.reply;
            messages.appendChild(botMsgDiv);
        } catch (e) {
            const elTyping = document.getElementById(typingId);
            if (elTyping) elTyping.remove();
            
            const errDiv = document.createElement('div');
            errDiv.className = 'ai-msg ai-msg-bot';
            errDiv.style.color = 'var(--red)';
            errDiv.textContent = 'Lỗi kết nối. Vui lòng thử lại sau.';
            messages.appendChild(errDiv);
        }
        messages.scrollTop = messages.scrollHeight;
    }

    send.addEventListener('click', sendMessage);
    input.addEventListener('keypress', (e) => { if (e.key === 'Enter') sendMessage(); });
});
    
