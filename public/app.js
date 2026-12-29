(function () {
  "use strict";

  var state = {
    studentName: "",
    studentClass: "",
    unlocked: false,
    lessons: [],
    activeLessonId: "",
    selectedLessonId: "",
    userPickedLesson: false,
    sending: false
  };

  var dom = {
    lessonSelect: document.getElementById("lesson-select"),
    tabBtnChat: document.getElementById("tab-btn-chat"),
    tabBtnReview: document.getElementById("tab-btn-review"),
    chatPanel: document.getElementById("chat-panel"),
    reviewPanel: document.getElementById("review-panel"),
    reviewContent: document.getElementById("review-content"),

    studentGate: document.getElementById("student-gate"),
    studentGateForm: document.getElementById("student-gate-form"),
    studentNameInput: document.getElementById("student-name"),
    studentClassInput: document.getElementById("student-class"),
    gateError: document.getElementById("gate-error"),

    studentBar: document.getElementById("student-bar"),
    studentInfoDisplay: document.getElementById("student-info-display"),
    changeStudentBtn: document.getElementById("change-student-btn"),

    chatLockedNotice: document.getElementById("chat-locked-notice"),
    suggestionChips: document.getElementById("suggestion-chips"),
    chatMessages: document.getElementById("chat-messages"),
    chatForm: document.getElementById("chat-form"),
    chatInput: document.getElementById("chat-input"),
    chatSendBtn: document.getElementById("chat-send-btn"),
    chatError: document.getElementById("chat-error")
  };

  function el(tag, className, text) {
    var node = document.createElement(tag);
    if (className) {
      node.className = className;
    }
    if (text !== undefined && text !== null) {
      node.textContent = String(text);
    }
    return node;
  }

  function showAlert(node, message) {
    node.textContent = message;
    node.classList.remove("hidden");
  }

  function clearAlert(node) {
    node.textContent = "";
    node.classList.add("hidden");
  }

  function getSelectedLesson() {
    var i;
    for (i = 0; i < state.lessons.length; i++) {
      if (state.lessons[i].id === state.selectedLessonId) {
        return state.lessons[i];
      }
    }
    for (i = 0; i < state.lessons.length; i++) {
      if (state.lessons[i].isActive) {
        return state.lessons[i];
      }
    }
    return state.lessons.length > 0 ? state.lessons[0] : null;
  }

  function setChatUnlocked(unlocked) {
    state.unlocked = unlocked;
    if (unlocked) {
      dom.studentGate.classList.add("hidden");
      dom.studentBar.classList.remove("hidden");
      dom.chatLockedNotice.classList.add("hidden");
      dom.studentInfoDisplay.textContent = state.studentName + " — Lớp " + state.studentClass;
      dom.chatInput.disabled = false;
      dom.chatSendBtn.disabled = state.sending;
    } else {
      dom.studentGate.classList.remove("hidden");
      dom.studentBar.classList.add("hidden");
      dom.chatLockedNotice.classList.remove("hidden");
      dom.chatInput.disabled = true;
      dom.chatSendBtn.disabled = true;
    }
    updateChipDisabledState();
  }

  function updateChipDisabledState() {
    var chips = dom.suggestionChips.querySelectorAll("button.chip-btn");
    var i;
    for (i = 0; i < chips.length; i++) {
      chips[i].disabled = !state.unlocked || state.sending;
    }
  }

  function switchTab(tabName) {
    var isChat = tabName === "chat";
    dom.tabBtnChat.classList.toggle("active", isChat);
    dom.tabBtnChat.setAttribute("aria-selected", isChat ? "true" : "false");
    dom.tabBtnReview.classList.toggle("active", !isChat);
    dom.tabBtnReview.setAttribute("aria-selected", !isChat ? "true" : "false");

    dom.chatPanel.classList.toggle("hidden", !isChat);
    dom.reviewPanel.classList.toggle("hidden", isChat);

    if (!isChat) {
      loadLessons(true);
    }
  }

  function populateLessonDropdown() {
    var select = dom.lessonSelect;
    while (select.firstChild) {
      select.removeChild(select.firstChild);
    }

    if (!state.lessons || state.lessons.length === 0) {
      var emptyOpt = el("option", "", "Chưa có bài học");
      emptyOpt.value = "";
      select.appendChild(emptyOpt);
      return;
    }

    var i;
    for (i = 0; i < state.lessons.length; i++) {
      var lesson = state.lessons[i];
      var opt = document.createElement("option");
      opt.value = lesson.id;
      opt.textContent = lesson.isActive ? lesson.title + " (Bài hiện hành)" : lesson.title;
      if (lesson.id === state.selectedLessonId) {
        opt.selected = true;
      }
      select.appendChild(opt);
    }
  }

  function renderSuggestionChips(lesson) {
    var container = dom.suggestionChips;
    while (container.firstChild) {
      container.removeChild(container.firstChild);
    }

    var faqs = lesson && Array.isArray(lesson.faqs) ? lesson.faqs : [];
    var limit = Math.min(faqs.length, 6);

    if (limit === 0) {
      container.appendChild(el("span", "chips-label", "Hãy nhập câu hỏi của em vào khung bên dưới."));
      return;
    }

    var i;
    for (i = 0; i < limit; i++) {
      (function (faqItem) {
        var btn = el("button", "chip-btn", faqItem.question);
        btn.type = "button";
        btn.disabled = !state.unlocked || state.sending;
        btn.addEventListener("click", function () {
          if (!state.unlocked || state.sending) {
            return;
          }
          dom.chatInput.value = faqItem.question;
          submitQuestion(faqItem.question);
        });
        container.appendChild(btn);
      })(faqs[i]);
    }
  }

  function appendWelcomeMessage() {
    if (dom.chatMessages.children.length > 0) {
      return;
    }
    var active = getSelectedLesson();
    var lessonName = active ? active.title : "Cầu lông lớp 10";
    appendMessage({
      role: "assistant",
      text: "Chào em! Thầy/Cô Trợ lý ảo Giáo dục thể chất 10 sẵn sàng giải đáp thắc mắc về bài \"" +
        lessonName + "\" cũng như các kiến thức cầu lông phổ thông.\nSau khi nhập Họ tên và Lớp, em hãy chọn gợi ý hoặc gõ câu hỏi bên dưới nhé.",
      sourceType: "lesson_content"
    });
  }

  function formatSourceBadge(sourceType) {
    switch (sourceType) {
      case "lesson_faq":
        return { label: "Bám sát bài học (Trọng tâm)", cls: "badge badge-primary" };
      case "lesson_content":
        return { label: "Bám sát bài học", cls: "badge badge-primary" };
      case "llm_grounded":
        return { label: "Trợ lý AI (Bám sát bài học)", cls: "badge badge-info" };
      case "general_badminton":
        return { label: "Kiến thức cầu lông phổ thông", cls: "badge badge-info" };
      case "out_of_scope":
        return { label: "Ngoài phạm vi môn học", cls: "badge badge-warning" };
      default:
        return null;
    }
  }

  function formatEmailIndicator(emailStatus) {
    switch (emailStatus) {
      case "sent":
        return { label: "Đã ghi nhận & gửi email tới giáo viên", cls: "badge badge-success" };
      case "not_configured":
        return { label: "Đã ghi nhận cho giáo viên (SMTP chưa cấu hình)", cls: "badge badge-neutral" };
      case "failed":
        return { label: "Đã lưu trên web (chưa gửi được email)", cls: "badge badge-warning" };
      case "pending":
        return { label: "Đã ghi nhận cho giáo viên", cls: "badge badge-neutral" };
      default:
        return null;
    }
  }

  function renderMultilineText(bubble, text) {
    var lines = String(text || "").split(/\r?\n/);
    var i;
    for (i = 0; i < lines.length; i++) {
      var line = lines[i];
      if (line.trim() === "" && lines.length > 1) {
        continue;
      }
      bubble.appendChild(el("p", "", line));
    }
  }

  function appendMessage(opts) {
    var wrapper = el("div", "chat-msg " + opts.role);
    var bubble = el("div", "msg-bubble");
    renderMultilineText(bubble, opts.text);
    wrapper.appendChild(bubble);

    if (opts.role === "assistant" && (opts.sourceType || opts.emailStatus || (opts.matchedRefs && opts.matchedRefs.length))) {
      var meta = el("div", "msg-meta");

      var srcBadge = formatSourceBadge(opts.sourceType);
      if (srcBadge) {
        meta.appendChild(el("span", srcBadge.cls, srcBadge.label));
      }

      if (opts.matchedRefs && opts.matchedRefs.length) {
        var j;
        for (j = 0; j < Math.min(opts.matchedRefs.length, 3); j++) {
          meta.appendChild(el("span", "badge badge-neutral", opts.matchedRefs[j]));
        }
      }

      var emailBadge = formatEmailIndicator(opts.emailStatus);
      if (emailBadge) {
        meta.appendChild(el("span", emailBadge.cls, emailBadge.label));
      }

      if (meta.children.length > 0) {
        wrapper.appendChild(meta);
      }
    }

    dom.chatMessages.appendChild(wrapper);
    dom.chatMessages.scrollTop = dom.chatMessages.scrollHeight;
    return wrapper;
  }

  function renderReview(lesson) {
    var root = dom.reviewContent;
    while (root.firstChild) {
      root.removeChild(root.firstChild);
    }

    if (!lesson) {
      root.appendChild(el("p", "card-subtitle", "Hiện chưa có dữ liệu bài học để ôn tập."));
      return;
    }

    // Header
    var header = el("div", "review-header");
    header.appendChild(el("h2", "review-title", lesson.title));
    if (lesson.subject) {
      header.appendChild(el("p", "review-subject", lesson.subject));
    }
    if (lesson.summary) {
      header.appendChild(el("p", "review-summary", lesson.summary));
    }
    root.appendChild(header);

    // Sections
    var sections = Array.isArray(lesson.sections) ? lesson.sections : [];
    if (sections.length > 0) {
      var secBlock = el("div", "review-block");
      secBlock.appendChild(el("h3", "review-block-title", "Phần 1. Hệ thống kiến thức trọng tâm"));

      var i;
      for (i = 0; i < sections.length; i++) {
        var sec = sections[i];
        var secCard = el("article", "section-card");
        var head = el("div", "section-card-head");
        if (sec.code) {
          head.appendChild(el("span", "section-code", sec.code));
        }
        head.appendChild(el("h4", "section-card-title", sec.title || "Mục kiến thức"));
        secCard.appendChild(head);

        if (sec.content) {
          secCard.appendChild(el("p", "section-content", sec.content));
        }

        if (Array.isArray(sec.keyPoints) && sec.keyPoints.length > 0) {
          var ul = el("ul", "key-points");
          var k;
          for (k = 0; k < sec.keyPoints.length; k++) {
            ul.appendChild(el("li", "", sec.keyPoints[k]));
          }
          secCard.appendChild(ul);
        }

        secBlock.appendChild(secCard);
      }
      root.appendChild(secBlock);
    }

    // Comparisons (Bảng 1)
    var comparisons = Array.isArray(lesson.comparisons) ? lesson.comparisons : [];
    if (comparisons.length > 0) {
      var cmpBlock = el("div", "review-block");
      cmpBlock.appendChild(el("h3", "review-block-title", "Bảng so sánh kĩ thuật"));

      var cmpWrap = el("div", "table-wrap");
      var cmpTable = el("table", "data-table");
      var cmpThead = document.createElement("thead");
      var cmpHeadRow = document.createElement("tr");
      cmpHeadRow.appendChild(el("th", "", "Tiêu chí"));
      cmpHeadRow.appendChild(el("th", "", comparisons[0].leftLabel || "Nội dung 1"));
      cmpHeadRow.appendChild(el("th", "", comparisons[0].rightLabel || "Nội dung 2"));
      cmpThead.appendChild(cmpHeadRow);
      cmpTable.appendChild(cmpThead);

      var cmpTbody = document.createElement("tbody");
      var c;
      for (c = 0; c < comparisons.length; c++) {
        var row = comparisons[c];
        var tr = document.createElement("tr");
        var tdCrit = el("td", "", row.criterion);
        tdCrit.style.fontWeight = "600";
        tr.appendChild(tdCrit);
        tr.appendChild(el("td", "", row.leftValue));
        tr.appendChild(el("td", "", row.rightValue));
        cmpTbody.appendChild(tr);
      }
      cmpTable.appendChild(cmpTbody);
      cmpWrap.appendChild(cmpTable);
      cmpBlock.appendChild(cmpWrap);
      root.appendChild(cmpBlock);
    }

    // Common Errors (Bảng 2)
    var errors = Array.isArray(lesson.commonErrors) ? lesson.commonErrors : [];
    if (errors.length > 0) {
      var errBlock = el("div", "review-block");
      errBlock.appendChild(el("h3", "review-block-title", "Các lỗi sai thường gặp và cách khắc phục"));

      var errWrap = el("div", "table-wrap");
      var errTable = el("table", "data-table");
      var errThead = document.createElement("thead");
      var errHeadRow = document.createElement("tr");
      errHeadRow.appendChild(el("th", "", "Lỗi thường gặp"));
      errHeadRow.appendChild(el("th", "", "Nguyên nhân phổ biến"));
      errHeadRow.appendChild(el("th", "", "Cách khắc phục"));
      errThead.appendChild(errHeadRow);
      errTable.appendChild(errThead);

      var errTbody = document.createElement("tbody");
      var e;
      for (e = 0; e < errors.length; e++) {
        var errRow = errors[e];
        var etr = document.createElement("tr");
        var tdErr = el("td", "", errRow.error);
        tdErr.style.fontWeight = "600";
        etr.appendChild(tdErr);
        etr.appendChild(el("td", "", errRow.cause));
        etr.appendChild(el("td", "", errRow.fix));
        errTbody.appendChild(etr);
      }
      errTable.appendChild(errTbody);
      errWrap.appendChild(errTable);
      errBlock.appendChild(errWrap);
      root.appendChild(errBlock);
    }

    // Interactive FAQs (Phần 2)
    var faqs = Array.isArray(lesson.faqs) ? lesson.faqs : [];
    if (faqs.length > 0) {
      var faqBlock = el("div", "review-block");
      faqBlock.appendChild(el("h3", "review-block-title", "Phần 2. Câu hỏi thường gặp & Hướng giải đáp"));

      var faqList = el("div", "faq-list");
      var f;
      for (f = 0; f < faqs.length; f++) {
        (function (faq, idx) {
          var item = el("div", "faq-item");
          var trigger = el("button", "faq-trigger");
          trigger.type = "button";
          trigger.setAttribute("aria-expanded", "false");

          var main = el("span", "faq-trigger-main");
          if (faq.category) {
            var catBadge = el("span", "badge badge-primary", faq.category);
            catBadge.style.alignSelf = "flex-start";
            main.appendChild(catBadge);
          }
          main.appendChild(el("span", "", (idx + 1) + ". " + faq.question));

          var chev = el("span", "faq-chevron", "▼");
          chev.setAttribute("aria-hidden", "true");

          trigger.appendChild(main);
          trigger.appendChild(chev);

          var body = el("div", "faq-body hidden");
          body.appendChild(el("p", "", faq.answer));

          var askWrap = el("div", "actions-row");
          var askBtn = el("button", "btn btn-secondary btn-sm", "Hỏi trợ lý thêm về câu này");
          askBtn.type = "button";
          askBtn.addEventListener("click", function () {
            switchTab("chat");
            dom.chatInput.value = faq.question;
            if (state.unlocked) {
              dom.chatInput.focus();
            } else {
              dom.studentNameInput.focus();
            }
          });
          askWrap.appendChild(askBtn);
          body.appendChild(askWrap);

          trigger.addEventListener("click", function () {
            var expanded = trigger.getAttribute("aria-expanded") === "true";
            trigger.setAttribute("aria-expanded", expanded ? "false" : "true");
            body.classList.toggle("hidden", expanded);
          });

          item.appendChild(trigger);
          item.appendChild(body);
          faqList.appendChild(item);
        })(faqs[f], f);
      }
      faqBlock.appendChild(faqList);
      root.appendChild(faqBlock);
    }
  }

  function loadLessons(preserveSelection) {
    return fetch("/api/lessons", { cache: "no-store" })
      .then(function (res) {
        if (!res.ok) {
          throw new Error("Không thể tải danh sách bài học.");
        }
        return res.json();
      })
      .then(function (data) {
        state.lessons = Array.isArray(data.lessons) ? data.lessons : [];
        state.activeLessonId = data.activeLessonId || "";

        var stillExists = false;
        if (preserveSelection && state.userPickedLesson && state.selectedLessonId) {
          var i;
          for (i = 0; i < state.lessons.length; i++) {
            if (state.lessons[i].id === state.selectedLessonId) {
              stillExists = true;
              break;
            }
          }
        }

        if (!stillExists) {
          state.selectedLessonId = state.activeLessonId || (state.lessons[0] ? state.lessons[0].id : "");
          state.userPickedLesson = false;
        }

        populateLessonDropdown();
        var current = getSelectedLesson();
        renderSuggestionChips(current);
        renderReview(current);
        appendWelcomeMessage();
      })
      .catch(function () {
        var root = dom.reviewContent;
        while (root.firstChild) {
          root.removeChild(root.firstChild);
        }
        root.appendChild(el("div", "alert alert-error", "Không thể kết nối máy chủ để tải dữ liệu bài học. Vui lòng thử lại."));
      });
  }

  function refreshSingleLesson(lessonId) {
    if (!lessonId) {
      return;
    }
    fetch("/api/lessons/" + encodeURIComponent(lessonId), { cache: "no-store" })
      .then(function (res) {
        if (!res.ok) {
          return null;
        }
        return res.json();
      })
      .then(function (data) {
        if (!data || !data.lesson) {
          return;
        }
        var i;
        for (i = 0; i < state.lessons.length; i++) {
          if (state.lessons[i].id === data.lesson.id) {
            state.lessons[i] = data.lesson;
            break;
          }
        }
        renderSuggestionChips(data.lesson);
        renderReview(data.lesson);
      })
      .catch(function () {
        // Fallback to already-loaded lesson copy
      });
  }

  function submitQuestion(rawQuestion) {
    clearAlert(dom.chatError);

    if (!state.unlocked || !state.studentName || !state.studentClass) {
      showAlert(dom.gateError, "Vui lòng nhập đầy đủ Họ và tên và Lớp trước khi gửi câu hỏi.");
      dom.studentNameInput.focus();
      return;
    }

    var question = String(rawQuestion || "").trim();
    if (!question) {
      showAlert(dom.chatError, "Vui lòng nhập nội dung câu hỏi.");
      dom.chatInput.focus();
      return;
    }
    if (question.length > 1000) {
      showAlert(dom.chatError, "Câu hỏi quá dài (tối đa 1000 kí tự).");
      return;
    }

    state.sending = true;
    dom.chatInput.disabled = true;
    dom.chatSendBtn.disabled = true;
    dom.chatSendBtn.textContent = "Đang gửi...";
    updateChipDisabledState();

    appendMessage({ role: "user", text: question });
    dom.chatInput.value = "";

    var pendingNode = appendMessage({
      role: "assistant",
      text: "Đang tìm câu trả lời phù hợp..."
    });

    fetch("/api/chat", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        studentName: state.studentName,
        studentClass: state.studentClass,
        question: question,
        lessonId: state.selectedLessonId || ""
      })
    })
      .then(function (res) {
        return res.json().then(function (body) {
          return { ok: res.ok, body: body };
        });
      })
      .then(function (result) {
        if (pendingNode && pendingNode.parentNode) {
          pendingNode.parentNode.removeChild(pendingNode);
        }
        if (!result.ok) {
          var errMsg = (result.body && result.body.error) ? result.body.error : "Không thể xử lý câu hỏi.";
          showAlert(dom.chatError, errMsg);
          dom.chatInput.value = question;
          return;
        }
        var payload = result.body || {};
        appendMessage({
          role: "assistant",
          text: payload.answer || "",
          sourceType: payload.sourceType,
          matchedRefs: payload.matchedRefs,
          emailStatus: payload.emailStatus
        });
      })
      .catch(function () {
        if (pendingNode && pendingNode.parentNode) {
          pendingNode.parentNode.removeChild(pendingNode);
        }
        showAlert(dom.chatError, "Lỗi kết nối máy chủ. Em vui lòng kiểm tra mạng và thử lại.");
        dom.chatInput.value = question;
      })
      .finally(function () {
        state.sending = false;
        if (state.unlocked) {
          dom.chatInput.disabled = false;
          dom.chatSendBtn.disabled = false;
          dom.chatInput.focus();
        }
        dom.chatSendBtn.textContent = "Gửi câu hỏi";
        updateChipDisabledState();
      });
  }

  // Event Listeners
  dom.studentGateForm.addEventListener("submit", function (e) {
    e.preventDefault();
    clearAlert(dom.gateError);

    var name = dom.studentNameInput.value.trim();
    var cls = dom.studentClassInput.value.trim();

    if (!name && !cls) {
      showAlert(dom.gateError, "Vui lòng nhập đầy đủ Họ và tên và Lớp (không được để trống).");
      dom.studentNameInput.focus();
      return;
    }
    if (!name) {
      showAlert(dom.gateError, "Vui lòng nhập Họ và tên hợp lệ (không chỉ gồm khoảng trắng).");
      dom.studentNameInput.focus();
      return;
    }
    if (!cls) {
      showAlert(dom.gateError, "Vui lòng nhập Lớp hợp lệ (ví dụ: 10A1).");
      dom.studentClassInput.focus();
      return;
    }
    if (name.length > 80) {
      showAlert(dom.gateError, "Họ và tên tối đa 80 kí tự.");
      dom.studentNameInput.focus();
      return;
    }
    if (cls.length > 30) {
      showAlert(dom.gateError, "Tên lớp tối đa 30 kí tự.");
      dom.studentClassInput.focus();
      return;
    }

    state.studentName = name;
    state.studentClass = cls;
    setChatUnlocked(true);
    dom.chatInput.focus();
  });

  dom.changeStudentBtn.addEventListener("click", function () {
    clearAlert(dom.gateError);
    dom.studentNameInput.value = state.studentName;
    dom.studentClassInput.value = state.studentClass;
    setChatUnlocked(false);
    dom.studentNameInput.focus();
  });

  dom.chatForm.addEventListener("submit", function (e) {
    e.preventDefault();
    submitQuestion(dom.chatInput.value);
  });

  dom.chatInput.addEventListener("keydown", function (e) {
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      if (!state.sending && state.unlocked) {
        submitQuestion(dom.chatInput.value);
      }
    }
  });

  dom.lessonSelect.addEventListener("change", function () {
    state.selectedLessonId = dom.lessonSelect.value;
    state.userPickedLesson = true;
    var current = getSelectedLesson();
    renderSuggestionChips(current);
    renderReview(current);
    refreshSingleLesson(state.selectedLessonId);
  });

  dom.tabBtnChat.addEventListener("click", function () {
    switchTab("chat");
  });

  dom.tabBtnReview.addEventListener("click", function () {
    switchTab("review");
  });

  // Init
  setChatUnlocked(false);
  loadLessons(false);
})();
