(function () {
  "use strict";

  var state = {
    authToken: "",
    authenticated: false,
    lessons: [],
    activeLessonId: "",
    questions: [],
    editingLessonId: null,
    editingWasActive: false,
    searchTimer: null
  };

  var dom = {
    teacherLogin: document.getElementById("teacher-login"),
    teacherLoginForm: document.getElementById("teacher-login-form"),
    teacherPasscode: document.getElementById("teacher-passcode"),
    loginSubmitBtn: document.getElementById("login-submit-btn"),
    loginError: document.getElementById("login-error"),
    logoutBtn: document.getElementById("teacher-logout-btn"),
    dashboard: document.getElementById("teacher-dashboard"),

    tabBtnQuestions: document.getElementById("tab-btn-questions"),
    tabBtnLessons: document.getElementById("tab-btn-lessons"),
    tabBtnSettings: document.getElementById("tab-btn-settings"),
    tabQuestions: document.getElementById("tab-questions"),
    tabLessons: document.getElementById("tab-lessons"),
    tabSettings: document.getElementById("tab-settings"),

    // Tab 1: Questions
    qTotalSummary: document.getElementById("q-total-summary"),
    qSearch: document.getElementById("q-search"),
    qLessonFilter: document.getElementById("q-lesson-filter"),
    qRefreshBtn: document.getElementById("q-refresh-btn"),
    questionsStatus: document.getElementById("questions-status"),
    questionsList: document.getElementById("questions-list"),

    // Tab 2: Lessons
    newLessonBtn: document.getElementById("new-lesson-btn"),
    lessonsStatus: document.getElementById("lessons-status"),
    lessonsList: document.getElementById("lessons-list"),
    lessonEditor: document.getElementById("lesson-editor"),
    lessonEditorTitle: document.getElementById("lesson-editor-title"),
    lessonEditorForm: document.getElementById("lesson-editor-form"),
    edTitle: document.getElementById("ed-title"),
    edSubject: document.getElementById("ed-subject"),
    edSummary: document.getElementById("ed-summary"),
    edIsActive: document.getElementById("ed-is-active"),
    edSectionsList: document.getElementById("ed-sections-list"),
    edComparisonsList: document.getElementById("ed-comparisons-list"),
    edErrorsList: document.getElementById("ed-errors-list"),
    edFaqsList: document.getElementById("ed-faqs-list"),
    addSectionBtn: document.getElementById("add-section-btn"),
    addComparisonBtn: document.getElementById("add-comparison-btn"),
    addErrorBtn: document.getElementById("add-error-btn"),
    addFaqBtn: document.getElementById("add-faq-btn"),
    lessonEditorError: document.getElementById("lesson-editor-error"),
    saveLessonBtn: document.getElementById("save-lesson-btn"),
    cancelLessonBtn: document.getElementById("cancel-lesson-btn"),

    // Tab 3: Settings
    settingsForm: document.getElementById("settings-form"),
    setTeacherEmail: document.getElementById("set-teacher-email"),
    setSmtpHost: document.getElementById("set-smtp-host"),
    setSmtpPort: document.getElementById("set-smtp-port"),
    setSmtpUser: document.getElementById("set-smtp-user"),
    setSmtpFrom: document.getElementById("set-smtp-from"),
    setSmtpPass: document.getElementById("set-smtp-pass"),
    setClearSmtpPass: document.getElementById("set-clear-smtp-pass"),
    smtpPassStatus: document.getElementById("smtp-pass-status"),
    setSmtpSsl: document.getElementById("set-smtp-ssl"),
    setLlmEnabled: document.getElementById("set-llm-enabled"),
    setLlmBaseUrl: document.getElementById("set-llm-base-url"),
    setLlmModel: document.getElementById("set-llm-model"),
    setLlmApiKey: document.getElementById("set-llm-api-key"),
    setClearLlmKey: document.getElementById("set-clear-llm-key"),
    llmKeyStatus: document.getElementById("llm-key-status"),
    settingsStatus: document.getElementById("settings-status"),
    saveSettingsBtn: document.getElementById("save-settings-btn"),
    testEmailBtn: document.getElementById("test-email-btn")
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

  function showAlert(node, type, message) {
    node.className = "alert alert-" + type;
    node.textContent = message;
    node.classList.remove("hidden");
  }

  function clearAlert(node) {
    node.textContent = "";
    node.classList.add("hidden");
  }

  function setAuthenticated(isAuth, expiredMessage) {
    state.authenticated = isAuth;
    if (isAuth) {
      dom.teacherLogin.classList.add("hidden");
      dom.dashboard.classList.remove("hidden");
      dom.logoutBtn.classList.remove("hidden");
      clearAlert(dom.loginError);
    } else {
      state.authToken = "";
      dom.teacherLogin.classList.remove("hidden");
      dom.dashboard.classList.add("hidden");
      dom.logoutBtn.classList.add("hidden");
      if (expiredMessage) {
        showAlert(dom.loginError, "error", expiredMessage);
      }
    }
  }

  function apiFetch(url, options) {
    var opts = options ? Object.assign({}, options) : {};
    opts.credentials = "same-origin";
    opts.cache = "no-store";
    opts.headers = Object.assign({}, opts.headers || {});
    if (state.authToken) {
      opts.headers["Authorization"] = "Bearer " + state.authToken;
    }
    return fetch(url, opts).then(function (res) {
      return res.text().then(function (raw) {
        var data = null;
        if (raw) {
          try {
            data = JSON.parse(raw);
          } catch (e) {
            data = null;
          }
        }
        if (res.status === 401 && url !== "/api/teacher/login" && url !== "/api/teacher/session") {
          setAuthenticated(false, "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.");
        }
        return { ok: res.ok, status: res.status, data: data };
      });
    });
  }

  function switchTab(tab) {
    var tabs = [
      { id: "questions", btn: dom.tabBtnQuestions, panel: dom.tabQuestions },
      { id: "lessons", btn: dom.tabBtnLessons, panel: dom.tabLessons },
      { id: "settings", btn: dom.tabBtnSettings, panel: dom.tabSettings }
    ];
    var i;
    for (i = 0; i < tabs.length; i++) {
      var active = tabs[i].id === tab;
      tabs[i].btn.classList.toggle("active", active);
      tabs[i].btn.setAttribute("aria-selected", active ? "true" : "false");
      tabs[i].panel.classList.toggle("hidden", !active);
    }

    if (tab === "questions") {
      loadQuestions();
    } else if (tab === "lessons") {
      loadLessons();
    } else if (tab === "settings") {
      loadSettings();
    }
  }

  function formatLocalTime(iso) {
    if (!iso) {
      return "";
    }
    var d = new Date(iso);
    if (isNaN(d.getTime())) {
      return iso;
    }
    try {
      return d.toLocaleString("vi-VN", {
        year: "numeric",
        month: "2-digit",
        day: "2-digit",
        hour: "2-digit",
        minute: "2-digit"
      });
    } catch (e) {
      return d.toLocaleString();
    }
  }

  function formatEmailStatus(status) {
    switch (status) {
      case "sent":
        return { label: "Đã gửi email", cls: "badge badge-success" };
      case "not_configured":
        return { label: "Chưa cấu hình SMTP", cls: "badge badge-warning" };
      case "failed":
        return { label: "Gửi lỗi", cls: "badge badge-danger" };
      case "pending":
        return { label: "Đang xử lý", cls: "badge badge-neutral" };
      default:
        return { label: status || "Không rõ", cls: "badge badge-neutral" };
    }
  }

  function formatSourceLabel(sourceType) {
    switch (sourceType) {
      case "lesson_faq":
        return "Bám sát FAQ bài học";
      case "lesson_content":
        return "Bám sát nội dung bài học";
      case "llm_grounded":
        return "Trợ lý AI (Bám sát bài học)";
      case "general_badminton":
        return "Kiến thức cầu lông phổ thông";
      case "out_of_scope":
        return "Ngoài phạm vi";
      default:
        return sourceType || "";
    }
  }

  // ---------- Tab 1: Student Questions ----------

  function loadQuestions() {
    clearAlert(dom.questionsStatus);
    var params = [];
    var lessonId = dom.qLessonFilter.value;
    var search = dom.qSearch.value.trim();
    if (lessonId) {
      params.push("lessonId=" + encodeURIComponent(lessonId));
    }
    if (search) {
      params.push("search=" + encodeURIComponent(search));
    }
    var url = "/api/teacher/questions" + (params.length ? "?" + params.join("&") : "");

    return apiFetch(url).then(function (res) {
      if (!res.ok) {
        if (res.status !== 401) {
          showAlert(dom.questionsStatus, "error", (res.data && res.data.error) || "Không thể tải danh sách câu hỏi.");
        }
        return;
      }
      var data = res.data || {};
      state.questions = Array.isArray(data.questions) ? data.questions : [];
      var total = typeof data.total === "number" ? data.total : state.questions.length;
      dom.qTotalSummary.textContent = "Tổng số: " + total + " câu hỏi được ghi nhận.";
      renderQuestions();
    }).catch(function () {
      showAlert(dom.questionsStatus, "error", "Lỗi kết nối khi tải câu hỏi học sinh.");
    });
  }

  function renderQuestions() {
    var list = dom.questionsList;
    while (list.firstChild) {
      list.removeChild(list.firstChild);
    }

    if (state.questions.length === 0) {
      list.appendChild(el("p", "card-subtitle", "Chưa có câu hỏi nào phù hợp với bộ lọc hiện tại."));
      return;
    }

    var i;
    for (i = 0; i < state.questions.length; i++) {
      (function (q) {
        var card = el("article", "question-card");

        var top = el("div", "question-card-top");
        var who = el("div", "");
        who.appendChild(el("span", "question-student", q.studentName + " "));
        who.appendChild(el("span", "badge badge-primary", "Lớp " + q.studentClass));
        if (q.lessonTitle) {
          var lessonSpan = el("span", "badge badge-neutral", q.lessonTitle);
          lessonSpan.style.marginLeft = "6px";
          who.appendChild(lessonSpan);
        }
        top.appendChild(who);

        top.appendChild(el("span", "question-meta", formatLocalTime(q.createdAt)));
        card.appendChild(top);

        card.appendChild(el("p", "question-text", "Câu hỏi: " + q.question));

        // Answer preview with expand/collapse
        var fullAnswer = q.answer || "";
        var isLong = fullAnswer.length > 220;
        var previewText = isLong ? fullAnswer.slice(0, 220) + "..." : fullAnswer;
        var ansBox = el("div", "answer-preview", previewText);
        card.appendChild(ansBox);

        var footer = el("div", "question-card-footer");
        var statusGroup = el("div", "header-actions");

        var emailInfo = formatEmailStatus(q.emailStatus);
        var emailBadge = el("span", emailInfo.cls, emailInfo.label);
        if (q.emailError) {
          emailBadge.title = q.emailError;
        }
        statusGroup.appendChild(emailBadge);

        if (q.sourceType) {
          statusGroup.appendChild(el("span", "badge badge-info", formatSourceLabel(q.sourceType)));
        }

        if (isLong) {
          var toggleBtn = el("button", "btn btn-secondary btn-sm", "Xem đầy đủ");
          toggleBtn.type = "button";
          var expanded = false;
          toggleBtn.addEventListener("click", function () {
            expanded = !expanded;
            ansBox.textContent = expanded ? fullAnswer : previewText;
            toggleBtn.textContent = expanded ? "Thu gọn" : "Xem đầy đủ";
          });
          statusGroup.appendChild(toggleBtn);
        }

        footer.appendChild(statusGroup);

        var delBtn = el("button", "btn btn-danger btn-sm", "Xóa");
        delBtn.type = "button";
        delBtn.addEventListener("click", function () {
          deleteQuestion(q.id, delBtn);
        });
        footer.appendChild(delBtn);

        card.appendChild(footer);

        if (q.emailStatus === "failed" && q.emailError) {
          card.appendChild(el("div", "email-error-hint", "Chi tiết lỗi email: " + q.emailError));
        }

        list.appendChild(card);
      })(state.questions[i]);
    }
  }

  function deleteQuestion(id, btn) {
    btn.disabled = true;
    apiFetch("/api/teacher/questions/" + encodeURIComponent(id), {
      method: "DELETE"
    }).then(function (res) {
      if (!res.ok) {
        btn.disabled = false;
        showAlert(dom.questionsStatus, "error", (res.data && res.data.error) || "Không thể xóa câu hỏi.");
        return;
      }
      loadQuestions();
    }).catch(function () {
      btn.disabled = false;
      showAlert(dom.questionsStatus, "error", "Lỗi kết nối khi xóa câu hỏi.");
    });
  }

  // ---------- Tab 2: Lessons & Structured Editor ----------

  function populateLessonFilter() {
    var current = dom.qLessonFilter.value;
    while (dom.qLessonFilter.firstChild) {
      dom.qLessonFilter.removeChild(dom.qLessonFilter.firstChild);
    }
    var allOpt = el("option", "", "Tất cả bài học");
    allOpt.value = "";
    dom.qLessonFilter.appendChild(allOpt);
    var i;
    for (i = 0; i < state.lessons.length; i++) {
      var l = state.lessons[i];
      var opt = document.createElement("option");
      opt.value = l.id;
      opt.textContent = l.title;
      if (l.id === current) {
        opt.selected = true;
      }
      dom.qLessonFilter.appendChild(opt);
    }
  }

  function loadLessons() {
    return apiFetch("/api/teacher/lessons").then(function (res) {
      if (!res.ok) {
        if (res.status !== 401) {
          showAlert(dom.lessonsStatus, "error", (res.data && res.data.error) || "Không thể tải danh sách bài học.");
        }
        return;
      }
      var data = res.data || {};
      state.lessons = Array.isArray(data.lessons) ? data.lessons : [];
      state.activeLessonId = data.activeLessonId || "";
      populateLessonFilter();
      renderLessons();
    }).catch(function () {
      showAlert(dom.lessonsStatus, "error", "Lỗi kết nối khi tải bài học.");
    });
  }

  function renderLessons() {
    var list = dom.lessonsList;
    while (list.firstChild) {
      list.removeChild(list.firstChild);
    }

    if (state.lessons.length === 0) {
      list.appendChild(el("p", "card-subtitle", "Chưa có bài học nào."));
      return;
    }

    var i;
    for (i = 0; i < state.lessons.length; i++) {
      (function (lesson) {
        var item = el("div", "lesson-item" + (lesson.isActive ? " is-active" : ""));
        var head = el("div", "lesson-item-head");

        var info = el("div", "");
        var titleRow = el("div", "header-actions");
        titleRow.appendChild(el("strong", "", lesson.title));
        if (lesson.isActive) {
          titleRow.appendChild(el("span", "badge badge-success", "Đang áp dụng"));
        }
        if (lesson.isDefault) {
          titleRow.appendChild(el("span", "badge badge-info", "Mặc định"));
        }
        info.appendChild(titleRow);

        if (lesson.subject) {
          info.appendChild(el("div", "question-meta", lesson.subject));
        }

        var secCount = Array.isArray(lesson.sections) ? lesson.sections.length : 0;
        var faqCount = Array.isArray(lesson.faqs) ? lesson.faqs.length : 0;
        info.appendChild(el("div", "question-meta", secCount + " mục kiến thức • " + faqCount + " câu hỏi FAQ"));

        head.appendChild(info);

        var actions = el("div", "lesson-item-actions");
        if (!lesson.isActive) {
          var actBtn = el("button", "btn btn-primary btn-sm", "Đặt làm bài hiện hành");
          actBtn.type = "button";
          actBtn.addEventListener("click", function () {
            activateLesson(lesson.id);
          });
          actions.appendChild(actBtn);
        }

        var editBtn = el("button", "btn btn-secondary btn-sm", "Chỉnh sửa");
        editBtn.type = "button";
        editBtn.addEventListener("click", function () {
          openLessonEditor(lesson);
        });
        actions.appendChild(editBtn);

        var delBtn = el("button", "btn btn-danger btn-sm", "Xóa");
        delBtn.type = "button";
        delBtn.disabled = state.lessons.length <= 1;
        if (state.lessons.length <= 1) {
          delBtn.title = "Không thể xóa bài học cuối cùng";
        }
        delBtn.addEventListener("click", function () {
          deleteLesson(lesson.id);
        });
        actions.appendChild(delBtn);

        head.appendChild(actions);
        item.appendChild(head);

        if (lesson.summary) {
          item.appendChild(el("p", "question-meta", lesson.summary));
        }

        list.appendChild(item);
      })(state.lessons[i]);
    }
  }

  function activateLesson(id) {
    clearAlert(dom.lessonsStatus);
    apiFetch("/api/teacher/lessons/" + encodeURIComponent(id) + "/activate", {
      method: "POST"
    }).then(function (res) {
      if (!res.ok) {
        showAlert(dom.lessonsStatus, "error", (res.data && res.data.error) || "Không thể kích hoạt bài học.");
        return;
      }
      showAlert(dom.lessonsStatus, "success", "Đã chuyển bài học hiện hành thành công.");
      loadLessons();
    }).catch(function () {
      showAlert(dom.lessonsStatus, "error", "Lỗi kết nối khi kích hoạt bài học.");
    });
  }

  function deleteLesson(id) {
    clearAlert(dom.lessonsStatus);
    apiFetch("/api/teacher/lessons/" + encodeURIComponent(id), {
      method: "DELETE"
    }).then(function (res) {
      if (!res.ok) {
        showAlert(dom.lessonsStatus, "error", (res.data && res.data.error) || "Không thể xóa bài học.");
        return;
      }
      if (state.editingLessonId === id) {
        closeLessonEditor();
      }
      showAlert(dom.lessonsStatus, "success", "Đã xóa bài học.");
      loadLessons();
    }).catch(function () {
      showAlert(dom.lessonsStatus, "error", "Lỗi kết nối khi xóa bài học.");
    });
  }

  // Dynamic Row Builders for Lesson Editor
  function createField(labelText, inputEl) {
    var wrap = el("div", "field");
    var lbl = document.createElement("label");
    lbl.textContent = labelText;
    wrap.appendChild(lbl);
    wrap.appendChild(inputEl);
    return wrap;
  }

  function addSectionRow(sec) {
    var s = sec || {};
    var card = el("div", "editor-row-card");
    card.dataset.itemId = s.id || "";

    var head = el("div", "editor-row-head");
    head.appendChild(el("span", "editor-row-label", "Mục kiến thức"));
    var rmBtn = el("button", "btn btn-danger btn-sm", "Xóa mục");
    rmBtn.type = "button";
    rmBtn.addEventListener("click", function () {
      card.parentNode.removeChild(card);
    });
    head.appendChild(rmBtn);
    card.appendChild(head);

    var grid = el("div", "form-grid form-grid-2");

    var codeInput = el("input", "input sec-code");
    codeInput.type = "text";
    codeInput.placeholder = "Ví dụ: 1.1";
    codeInput.value = s.code || "";
    grid.appendChild(createField("Mã mục (Code)", codeInput));

    var titleInput = el("input", "input sec-title");
    titleInput.type = "text";
    titleInput.placeholder = "Ví dụ: Cách cầm vợt và tư thế chuẩn bị";
    titleInput.value = s.title || "";
    grid.appendChild(createField("Tiêu đề mục", titleInput));

    var contentArea = el("textarea", "textarea sec-content");
    contentArea.rows = 3;
    contentArea.placeholder = "Nội dung giải thích chi tiết...";
    contentArea.value = s.content || "";
    var contentField = createField("Nội dung chính", contentArea);
    contentField.style.gridColumn = "1 / -1";
    grid.appendChild(contentField);

    var kpArea = el("textarea", "textarea sec-keypoints");
    kpArea.rows = 3;
    kpArea.placeholder = "Mỗi ý trọng tâm ghi trên một dòng...";
    kpArea.value = Array.isArray(s.keyPoints) ? s.keyPoints.join("\n") : "";
    var kpField = createField("Các ý trọng tâm (mỗi ý 1 dòng)", kpArea);
    kpField.style.gridColumn = "1 / -1";
    grid.appendChild(kpField);

    card.appendChild(grid);
    dom.edSectionsList.appendChild(card);
  }

  function addComparisonRow(cmp) {
    var c = cmp || {};
    var card = el("div", "editor-row-card");

    var head = el("div", "editor-row-head");
    head.appendChild(el("span", "editor-row-label", "Dòng so sánh"));
    var rmBtn = el("button", "btn btn-danger btn-sm", "Xóa dòng");
    rmBtn.type = "button";
    rmBtn.addEventListener("click", function () {
      card.parentNode.removeChild(card);
    });
    head.appendChild(rmBtn);
    card.appendChild(head);

    var grid = el("div", "form-grid form-grid-2");

    var critInput = el("input", "input cmp-criterion");
    critInput.type = "text";
    critInput.placeholder = "Ví dụ: Vị trí chân";
    critInput.value = c.criterion || "";
    var critField = createField("Tiêu chí so sánh", critInput);
    critField.style.gridColumn = "1 / -1";
    grid.appendChild(critField);

    var leftLabel = el("input", "input cmp-left-label");
    leftLabel.type = "text";
    leftLabel.placeholder = "Ví dụ: Giao cầu trái tay";
    leftLabel.value = c.leftLabel || "";
    grid.appendChild(createField("Tên kĩ thuật 1", leftLabel));

    var rightLabel = el("input", "input cmp-right-label");
    rightLabel.type = "text";
    rightLabel.placeholder = "Ví dụ: Giao cầu thuận tay";
    rightLabel.value = c.rightLabel || "";
    grid.appendChild(createField("Tên kĩ thuật 2", rightLabel));

    var leftVal = el("textarea", "textarea cmp-left-val");
    leftVal.rows = 2;
    leftVal.value = c.leftValue || "";
    grid.appendChild(createField("Đặc điểm kĩ thuật 1", leftVal));

    var rightVal = el("textarea", "textarea cmp-right-val");
    rightVal.rows = 2;
    rightVal.value = c.rightValue || "";
    grid.appendChild(createField("Đặc điểm kĩ thuật 2", rightVal));

    card.appendChild(grid);
    dom.edComparisonsList.appendChild(card);
  }

  function addErrorRow(err) {
    var r = err || {};
    var card = el("div", "editor-row-card");

    var head = el("div", "editor-row-head");
    head.appendChild(el("span", "editor-row-label", "Lỗi sai thường gặp"));
    var rmBtn = el("button", "btn btn-danger btn-sm", "Xóa lỗi");
    rmBtn.type = "button";
    rmBtn.addEventListener("click", function () {
      card.parentNode.removeChild(card);
    });
    head.appendChild(rmBtn);
    card.appendChild(head);

    var grid = el("div", "form-grid");

    var errInput = el("input", "input err-name");
    errInput.type = "text";
    errInput.placeholder = "Tên lỗi thường gặp";
    errInput.value = r.error || "";
    grid.appendChild(createField("Lỗi thường gặp", errInput));

    var causeInput = el("textarea", "textarea err-cause");
    causeInput.rows = 2;
    causeInput.value = r.cause || "";
    grid.appendChild(createField("Nguyên nhân phổ biến", causeInput));

    var fixInput = el("textarea", "textarea err-fix");
    fixInput.rows = 2;
    fixInput.value = r.fix || "";
    grid.appendChild(createField("Cách khắc phục", fixInput));

    card.appendChild(grid);
    dom.edErrorsList.appendChild(card);
  }

  function addFaqRow(faq) {
    var f = faq || {};
    var card = el("div", "editor-row-card");
    card.dataset.itemId = f.id || "";

    var head = el("div", "editor-row-head");
    head.appendChild(el("span", "editor-row-label", "Câu hỏi thường gặp (FAQ)"));
    var rmBtn = el("button", "btn btn-danger btn-sm", "Xóa FAQ");
    rmBtn.type = "button";
    rmBtn.addEventListener("click", function () {
      card.parentNode.removeChild(card);
    });
    head.appendChild(rmBtn);
    card.appendChild(head);

    var grid = el("div", "form-grid form-grid-2");

    var catInput = el("input", "input faq-category");
    catInput.type = "text";
    catInput.placeholder = "Ví dụ: Kĩ thuật / Luật thi đấu";
    catInput.value = f.category || "";
    grid.appendChild(createField("Nhóm câu hỏi", catInput));

    var kwInput = el("input", "input faq-keywords");
    kwInput.type = "text";
    kwInput.placeholder = "Ví dụ: chân trước, kiễng gót, trọng tâm";
    kwInput.value = Array.isArray(f.keywords) ? f.keywords.join(", ") : "";
    grid.appendChild(createField("Từ khóa (phân cách bởi dấu phẩy)", kwInput));

    var qInput = el("input", "input faq-question");
    qInput.type = "text";
    qInput.placeholder = "Câu hỏi dự kiến của học sinh...";
    qInput.value = f.question || "";
    var qField = createField("Câu hỏi", qInput);
    qField.style.gridColumn = "1 / -1";
    grid.appendChild(qField);

    var aInput = el("textarea", "textarea faq-answer");
    aInput.rows = 3;
    aInput.placeholder = "Hướng giải đáp chi tiết...";
    aInput.value = f.answer || "";
    var aField = createField("Hướng giải đáp", aInput);
    aField.style.gridColumn = "1 / -1";
    grid.appendChild(aField);

    card.appendChild(grid);
    dom.edFaqsList.appendChild(card);
  }

  function clearContainer(node) {
    while (node.firstChild) {
      node.removeChild(node.firstChild);
    }
  }

  function openLessonEditor(lesson) {
    clearAlert(dom.lessonEditorError);
    clearAlert(dom.lessonsStatus);
    clearContainer(dom.edSectionsList);
    clearContainer(dom.edComparisonsList);
    clearContainer(dom.edErrorsList);
    clearContainer(dom.edFaqsList);

    if (lesson) {
      state.editingLessonId = lesson.id;
      state.editingWasActive = Boolean(lesson.isActive);
      dom.lessonEditorTitle.textContent = "Chỉnh sửa bài học: " + lesson.title;
      dom.edTitle.value = lesson.title || "";
      dom.edSubject.value = lesson.subject || "";
      dom.edSummary.value = lesson.summary || "";
      dom.edIsActive.checked = Boolean(lesson.isActive);

      var secs = Array.isArray(lesson.sections) ? lesson.sections : [];
      var cmps = Array.isArray(lesson.comparisons) ? lesson.comparisons : [];
      var errs = Array.isArray(lesson.commonErrors) ? lesson.commonErrors : [];
      var faqs = Array.isArray(lesson.faqs) ? lesson.faqs : [];

      var i;
      for (i = 0; i < secs.length; i++) addSectionRow(secs[i]);
      for (i = 0; i < cmps.length; i++) addComparisonRow(cmps[i]);
      for (i = 0; i < errs.length; i++) addErrorRow(errs[i]);
      for (i = 0; i < faqs.length; i++) addFaqRow(faqs[i]);
    } else {
      state.editingLessonId = null;
      state.editingWasActive = false;
      dom.lessonEditorTitle.textContent = "Tạo bài học mới";
      dom.edTitle.value = "";
      dom.edSubject.value = "Giáo dục thể chất 10 — Nội dung tự chọn: Cầu lông";
      dom.edSummary.value = "";
      dom.edIsActive.checked = true;
      addSectionRow({ code: "1.1", title: "", content: "", keyPoints: [] });
    }

    dom.lessonEditor.classList.remove("hidden");
    dom.lessonEditor.scrollIntoView({ behavior: "smooth", block: "start" });
  }

  function closeLessonEditor() {
    state.editingLessonId = null;
    state.editingWasActive = false;
    dom.lessonEditor.classList.add("hidden");
    clearAlert(dom.lessonEditorError);
  }

  function collectEditorPayload() {
    var sections = [];
    var secCards = dom.edSectionsList.querySelectorAll(".editor-row-card");
    var i;
    for (i = 0; i < secCards.length; i++) {
      var sc = secCards[i];
      var code = sc.querySelector(".sec-code").value.trim();
      var title = sc.querySelector(".sec-title").value.trim();
      var content = sc.querySelector(".sec-content").value.trim();
      var kpRaw = sc.querySelector(".sec-keypoints").value.split(/\r?\n/);
      var keyPoints = [];
      var k;
      for (k = 0; k < kpRaw.length; k++) {
        var line = kpRaw[k].trim();
        if (line) keyPoints.push(line);
      }
      if (code || title || content || keyPoints.length > 0) {
        sections.push({
          id: sc.dataset.itemId || ("sec-" + (sections.length + 1)),
          code: code,
          title: title,
          content: content,
          keyPoints: keyPoints
        });
      }
    }

    var comparisons = [];
    var cmpCards = dom.edComparisonsList.querySelectorAll(".editor-row-card");
    for (i = 0; i < cmpCards.length; i++) {
      var cc = cmpCards[i];
      var criterion = cc.querySelector(".cmp-criterion").value.trim();
      var leftLabel = cc.querySelector(".cmp-left-label").value.trim();
      var rightLabel = cc.querySelector(".cmp-right-label").value.trim();
      var leftValue = cc.querySelector(".cmp-left-val").value.trim();
      var rightValue = cc.querySelector(".cmp-right-val").value.trim();
      if (criterion || leftValue || rightValue) {
        comparisons.push({
          criterion: criterion,
          leftLabel: leftLabel || "Kĩ thuật 1",
          leftValue: leftValue,
          rightLabel: rightLabel || "Kĩ thuật 2",
          rightValue: rightValue
        });
      }
    }

    var commonErrors = [];
    var errCards = dom.edErrorsList.querySelectorAll(".editor-row-card");
    for (i = 0; i < errCards.length; i++) {
      var ec = errCards[i];
      var errName = ec.querySelector(".err-name").value.trim();
      var cause = ec.querySelector(".err-cause").value.trim();
      var fix = ec.querySelector(".err-fix").value.trim();
      if (errName || cause || fix) {
        commonErrors.push({
          error: errName,
          cause: cause,
          fix: fix
        });
      }
    }

    var faqs = [];
    var faqCards = dom.edFaqsList.querySelectorAll(".editor-row-card");
    for (i = 0; i < faqCards.length; i++) {
      var fc = faqCards[i];
      var category = fc.querySelector(".faq-category").value.trim();
      var question = fc.querySelector(".faq-question").value.trim();
      var answer = fc.querySelector(".faq-answer").value.trim();
      var kwRaw = fc.querySelector(".faq-keywords").value.split(",");
      var keywords = [];
      var w;
      for (w = 0; w < kwRaw.length; w++) {
        var kw = kwRaw[w].trim();
        if (kw) keywords.push(kw);
      }
      if (question || answer) {
        faqs.push({
          id: fc.dataset.itemId || ("faq-" + (faqs.length + 1)),
          category: category,
          question: question,
          answer: answer,
          keywords: keywords
        });
      }
    }

    return {
      title: dom.edTitle.value.trim(),
      subject: dom.edSubject.value.trim(),
      summary: dom.edSummary.value.trim(),
      isActive: dom.edIsActive.checked,
      sections: sections,
      comparisons: comparisons,
      commonErrors: commonErrors,
      faqs: faqs
    };
  }

  function saveLesson(e) {
    e.preventDefault();
    clearAlert(dom.lessonEditorError);
    var payload = collectEditorPayload();

    if (!payload.title) {
      showAlert(dom.lessonEditorError, "error", "Vui lòng nhập Tên bài học.");
      dom.edTitle.focus();
      return;
    }

    dom.saveLessonBtn.disabled = true;
    dom.saveLessonBtn.textContent = "Đang lưu...";

    var isUpdate = Boolean(state.editingLessonId);
    var url = isUpdate
      ? "/api/teacher/lessons/" + encodeURIComponent(state.editingLessonId)
      : "/api/teacher/lessons";
    var method = isUpdate ? "PUT" : "POST";

    apiFetch(url, {
      method: method,
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload)
    }).then(function (res) {
      if (!res.ok) {
        showAlert(dom.lessonEditorError, "error", (res.data && res.data.error) || "Không thể lưu bài học.");
        return;
      }
      var savedId = (res.data && res.data.lesson && res.data.lesson.id) || state.editingLessonId;
      var shouldActivate = isUpdate && payload.isActive && !state.editingWasActive && savedId;

      var finalize = function () {
        closeLessonEditor();
        showAlert(dom.lessonsStatus, "success", isUpdate ? "Đã cập nhật bài học thành công." : "Đã tạo bài học mới thành công.");
        loadLessons();
      };

      if (shouldActivate) {
        return apiFetch("/api/teacher/lessons/" + encodeURIComponent(savedId) + "/activate", {
          method: "POST"
        }).then(finalize);
      }
      finalize();
    }).catch(function () {
      showAlert(dom.lessonEditorError, "error", "Lỗi kết nối khi lưu bài học.");
    }).finally(function () {
      dom.saveLessonBtn.disabled = false;
      dom.saveLessonBtn.textContent = "Lưu bài học";
    });
  }

  // ---------- Tab 3: Settings ----------

  function applySettingsDto(s) {
    if (!s) return;
    dom.setTeacherEmail.value = s.teacherEmail || "hn4956804@gmail.com";
    dom.setSmtpHost.value = s.smtpHost || "";
    dom.setSmtpPort.value = s.smtpPort || 587;
    dom.setSmtpUser.value = s.smtpUser || "";
    dom.setSmtpFrom.value = s.smtpFrom || "";
    dom.setSmtpSsl.checked = s.smtpSsl !== false;

    dom.setSmtpPass.value = "";
    dom.setClearSmtpPass.checked = false;
    if (s.hasSmtpPass) {
      dom.smtpPassStatus.textContent = "Đã lưu mật khẩu";
      dom.smtpPassStatus.className = "badge badge-success";
      dom.setSmtpPass.placeholder = "Đã lưu (để trống để giữ nguyên)";
    } else {
      dom.smtpPassStatus.textContent = "Chưa lưu";
      dom.smtpPassStatus.className = "badge badge-neutral";
      dom.setSmtpPass.placeholder = "Nhập mật khẩu SMTP";
    }

    dom.setLlmEnabled.checked = Boolean(s.llmEnabled);
    dom.setLlmBaseUrl.value = s.llmBaseUrl || "https://api.openai.com/v1/chat/completions";
    dom.setLlmModel.value = s.llmModel || "gpt-4o-mini";

    dom.setLlmApiKey.value = "";
    dom.setClearLlmKey.checked = false;
    if (s.hasLlmApiKey) {
      dom.llmKeyStatus.textContent = "Đã lưu API Key";
      dom.llmKeyStatus.className = "badge badge-success";
      dom.setLlmApiKey.placeholder = "Đã lưu (để trống để giữ nguyên)";
    } else {
      dom.llmKeyStatus.textContent = "Chưa lưu";
      dom.llmKeyStatus.className = "badge badge-neutral";
      dom.setLlmApiKey.placeholder = "Nhập API Key mới";
    }
  }

  function loadSettings() {
    clearAlert(dom.settingsStatus);
    return apiFetch("/api/teacher/settings").then(function (res) {
      if (!res.ok) {
        if (res.status !== 401) {
          showAlert(dom.settingsStatus, "error", (res.data && res.data.error) || "Không thể tải cài đặt.");
        }
        return;
      }
      applySettingsDto(res.data);
    }).catch(function () {
      showAlert(dom.settingsStatus, "error", "Lỗi kết nối khi tải cài đặt.");
    });
  }

  function saveSettings(e) {
    e.preventDefault();
    clearAlert(dom.settingsStatus);

    var teacherEmail = dom.setTeacherEmail.value.trim();
    if (!teacherEmail || teacherEmail.indexOf("@") === -1 || /\s/.test(teacherEmail)) {
      showAlert(dom.settingsStatus, "error", "Email giáo viên không hợp lệ.");
      dom.setTeacherEmail.focus();
      return;
    }

    var portNum = parseInt(dom.setSmtpPort.value, 10);
    if (isNaN(portNum) || portNum < 1 || portNum > 65535) {
      showAlert(dom.settingsStatus, "error", "SMTP Port phải nằm trong khoảng 1 đến 65535.");
      dom.setSmtpPort.focus();
      return;
    }

    var payload = {
      teacherEmail: teacherEmail,
      smtpHost: dom.setSmtpHost.value.trim(),
      smtpPort: portNum,
      smtpUser: dom.setSmtpUser.value.trim(),
      smtpPass: dom.setSmtpPass.value,
      clearSmtpPass: dom.setClearSmtpPass.checked,
      smtpSsl: dom.setSmtpSsl.checked,
      smtpFrom: dom.setSmtpFrom.value.trim(),
      llmEnabled: dom.setLlmEnabled.checked,
      llmBaseUrl: dom.setLlmBaseUrl.value.trim(),
      llmModel: dom.setLlmModel.value.trim(),
      llmApiKey: dom.setLlmApiKey.value,
      clearLlmApiKey: dom.setClearLlmKey.checked
    };

    dom.saveSettingsBtn.disabled = true;
    dom.saveSettingsBtn.textContent = "Đang lưu...";

    apiFetch("/api/teacher/settings", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload)
    }).then(function (res) {
      if (!res.ok) {
        showAlert(dom.settingsStatus, "error", (res.data && res.data.error) || "Không thể lưu cài đặt.");
        return;
      }
      applySettingsDto(res.data);
      showAlert(dom.settingsStatus, "success", "Đã lưu cài đặt hệ thống thành công.");
    }).catch(function () {
      showAlert(dom.settingsStatus, "error", "Lỗi kết nối khi lưu cài đặt.");
    }).finally(function () {
      dom.saveSettingsBtn.disabled = false;
      dom.saveSettingsBtn.textContent = "Lưu cài đặt";
    });
  }

  function sendTestEmail() {
    clearAlert(dom.settingsStatus);
    dom.testEmailBtn.disabled = true;
    dom.testEmailBtn.textContent = "Đang gửi kiểm tra...";

    apiFetch("/api/teacher/test-email", {
      method: "POST"
    }).then(function (res) {
      var data = res.data || {};
      if (!res.ok) {
        showAlert(dom.settingsStatus, "error", data.error || "Không thể gửi email kiểm tra.");
        return;
      }
      if (data.emailStatus === "sent") {
        showAlert(dom.settingsStatus, "success", "Đã gửi email kiểm tra thành công tới: " + (data.recipient || ""));
      } else if (data.emailStatus === "not_configured") {
        showAlert(dom.settingsStatus, "info", "Chưa cấu hình máy chủ SMTP (" + (data.error || "Vui lòng nhập SMTP Host và lưu cài đặt trước") + ").");
      } else {
        showAlert(dom.settingsStatus, "error", "Gửi email kiểm tra thất bại tới " + (data.recipient || "") + ": " + (data.error || "Lỗi không xác định"));
      }
    }).catch(function () {
      showAlert(dom.settingsStatus, "error", "Lỗi kết nối khi gửi email kiểm tra.");
    }).finally(function () {
      dom.testEmailBtn.disabled = false;
      dom.testEmailBtn.textContent = "Gửi email kiểm tra";
    });
  }

  // ---------- Auth & Init ----------

  function loadInitialDashboardData() {
    loadLessons().then(function () {
      loadQuestions();
    });
    loadSettings();
  }

  dom.teacherLoginForm.addEventListener("submit", function (e) {
    e.preventDefault();
    clearAlert(dom.loginError);
    var passcode = dom.teacherPasscode.value;
    if (!passcode || !passcode.trim()) {
      showAlert(dom.loginError, "error", "Vui lòng nhập mã truy cập giáo viên.");
      dom.teacherPasscode.focus();
      return;
    }

    dom.loginSubmitBtn.disabled = true;
    dom.loginSubmitBtn.textContent = "Đang xác thực...";

    apiFetch("/api/teacher/login", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ passcode: passcode })
    }).then(function (res) {
      if (!res.ok) {
        showAlert(dom.loginError, "error", (res.data && res.data.error) || "Mã truy cập không chính xác.");
        dom.teacherPasscode.select();
        return;
      }
      state.authToken = (res.data && res.data.token) || "";
      dom.teacherPasscode.value = "";
      setAuthenticated(true);
      loadInitialDashboardData();
    }).catch(function () {
      showAlert(dom.loginError, "error", "Lỗi kết nối máy chủ.");
    }).finally(function () {
      dom.loginSubmitBtn.disabled = false;
      dom.loginSubmitBtn.textContent = "Đăng nhập";
    });
  });

  dom.logoutBtn.addEventListener("click", function () {
    apiFetch("/api/teacher/logout", { method: "POST" }).finally(function () {
      setAuthenticated(false);
      dom.teacherPasscode.value = "";
    });
  });

  // Tab bindings
  dom.tabBtnQuestions.addEventListener("click", function () { switchTab("questions"); });
  dom.tabBtnLessons.addEventListener("click", function () { switchTab("lessons"); });
  dom.tabBtnSettings.addEventListener("click", function () { switchTab("settings"); });

  // Questions filters
  dom.qRefreshBtn.addEventListener("click", function () { loadQuestions(); });
  dom.qLessonFilter.addEventListener("change", function () { loadQuestions(); });
  dom.qSearch.addEventListener("input", function () {
    if (state.searchTimer) {
      clearTimeout(state.searchTimer);
    }
    state.searchTimer = setTimeout(function () {
      loadQuestions();
    }, 250);
  });

  // Lesson editor bindings
  dom.newLessonBtn.addEventListener("click", function () { openLessonEditor(null); });
  dom.cancelLessonBtn.addEventListener("click", closeLessonEditor);
  dom.addSectionBtn.addEventListener("click", function () { addSectionRow({}); });
  dom.addComparisonBtn.addEventListener("click", function () { addComparisonRow({}); });
  dom.addErrorBtn.addEventListener("click", function () { addErrorRow({}); });
  dom.addFaqBtn.addEventListener("click", function () { addFaqRow({}); });
  dom.lessonEditorForm.addEventListener("submit", saveLesson);

  // Settings bindings
  dom.settingsForm.addEventListener("submit", saveSettings);
  dom.testEmailBtn.addEventListener("click", sendTestEmail);

  // Startup session check
  apiFetch("/api/teacher/session").then(function (res) {
    if (res.ok && res.data && res.data.authenticated) {
      setAuthenticated(true);
      loadInitialDashboardData();
    } else {
      setAuthenticated(false);
    }
  }).catch(function () {
    setAuthenticated(false);
  });
})();
