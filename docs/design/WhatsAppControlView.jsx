import React, { useState } from "react";

const INITIAL_CHATS = [
  {
    id: "c1",
    name: "Carlos (PC Link)",
    lastMsg: "Ya quedó el código, revísalo",
    time: "18:42",
    unread: 2,
    messages: [
      { id: 1, from: "them", text: "Bro, ¿viste el avance del PanelBOS?", time: "18:38" },
      { id: 2, from: "them", text: "Ya quedó el código, revísalo en GitHub", time: "18:39" },
      { id: 3, from: "me", text: "De una, ahorita lo compilo y testeo", time: "18:40" },
    ],
  },
  {
    id: "c2",
    name: "Grupo Ingeniería",
    lastMsg: "Suban el avance al repo",
    time: "18:35",
    unread: 5,
    messages: [
      { id: 1, from: "them", text: "Suban el avance al repo", time: "18:35" },
    ],
  },
];

const QUICK_REPLIES = [
  "👍 De acuerdo",
  "🚀 Revisando",
  "⏳ En un momento",
  "❌ Ocupado",
  "🔥 ¡Listo!",
  "📞 En llamada",
];

export function WhatsAppControlView({ chats = INITIAL_CHATS, onSendMessage }) {
  const [search, setSearch] = useState("");
  const [selectedChatId, setSelectedChatId] = useState(chats[0]?.id ?? null);
  const [draft, setDraft] = useState("");

  const filteredChats = chats.filter((c) =>
    c.name.toLowerCase().includes(search.toLowerCase()) ||
    c.lastMsg.toLowerCase().includes(search.toLowerCase())
  );

  const activeChat = chats.find((c) => c.id === selectedChatId) ?? chats[0];

  const handleSend = (textToSend) => {
    const clean = (textToSend ?? draft).trim();
    if (!clean || !activeChat) return;
    onSendMessage?.({ chatId: activeChat.id, text: clean });
    if (!textToSend) setDraft("");
  };

  return (
    <div className="aero-grid-two-col">
      {/* Bandeja de chats */}
      <section className="aero-panel wa-chats-panel">
        <div className="panel-heading">WHATSAPP CHATS</div>
        <input
          type="text"
          className="wa-search"
          placeholder="Search chats..."
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />

        <div className="wa-chat-list">
          {filteredChats.map((chat) => (
            <button
              key={chat.id}
              type="button"
              className={`wa-chat-item ${chat.id === activeChat?.id ? "is-selected" : ""}`}
              onClick={() => setSelectedChatId(chat.id)}
            >
              <div className="wa-chat-top">
                <strong>{chat.name}</strong>
                <span>{chat.time}</span>
              </div>
              <div className="wa-chat-bottom">
                <span>{chat.lastMsg}</span>
                {chat.unread > 0 && <span className="wa-badge">{chat.unread}</span>}
              </div>
            </button>
          ))}
        </div>
      </section>

      {/* Conversación activa y envío */}
      <section className="aero-panel wa-thread-panel">
        <div className="panel-heading">
          ACTIVE CHAT • {activeChat?.name ?? "Sin selección"}
        </div>

        <div className="wa-messages">
          {activeChat?.messages.map((msg) => (
            <div key={msg.id} className={`wa-bubble ${msg.from === "me" ? "is-me" : "is-them"}`}>
              <p>{msg.text}</p>
              <small>{msg.time}</small>
            </div>
          ))}
        </div>

        <div className="wa-quick-replies">
          {QUICK_REPLIES.map((preset) => (
            <button
              key={preset}
              type="button"
              className="aero-btn wa-preset-btn"
              onClick={() => handleSend(preset)}
            >
              {preset}
            </button>
          ))}
        </div>

        <div className="wa-composer">
          <input
            type="text"
            placeholder="Escribe un mensaje rápido..."
            value={draft}
            onChange={(e) => setDraft(e.target.value)}
            onKeyDown={(e) => e.key === "Enter" && handleSend()}
          />
          <button type="button" className="aero-btn wa-send-btn" onClick={() => handleSend()}>
            ➤ SEND
          </button>
        </div>
      </section>
    </div>
  );
}