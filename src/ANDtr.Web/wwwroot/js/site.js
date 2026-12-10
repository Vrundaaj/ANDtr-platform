// FILE: site.js (FRONT END). Our JavaScript. It runs in the browser on every page.
// Shared page behaviour: back-button protection, fading messages, Yes / No confirmations,
// login / logout redirect circle, live search,
// password show / hide and strength meter.
(() => {
  // ---- Forms marked data-confirm ask Yes / No in a dialog before they submit ----
  // Listens on the document, so rows added later by the live search are covered too.
  // The Yes / No box, and the form that is waiting for an answer.
  let confirmDialog = null;
  let pendingForm = null;

  // Opens the Yes / No box for a form.
  const openConfirm = form => {
    // Build the box the first time it is needed.
    if (!confirmDialog) {
      confirmDialog = document.createElement('dialog');
      confirmDialog.className = 'confirm-dialog';
      confirmDialog.innerHTML = `
        <p class="confirm-title"></p>
        <p class="confirm-detail"></p>
        <div class="confirm-buttons">
          <button type="button" class="btn btn-light" data-answer="no">No</button>
          <button type="button" class="btn" data-answer="yes"></button>
        </div>`;
      document.body.append(confirmDialog);
      // No: just close the box.
      confirmDialog.querySelector('[data-answer="no"]').addEventListener('click', () => confirmDialog.close());
      // Clicking the dimmed background also counts as No.
      confirmDialog.addEventListener('click', event => {
        if (event.target === confirmDialog) {
          confirmDialog.close();
        }
      });
      // form.submit() skips the submit event, so the dialog does not open again.
      confirmDialog.querySelector('[data-answer="yes"]').addEventListener('click', () => {
        confirmDialog.close();
        // Forms marked data-update are sent in the background with the spinning circle (see below).
        if (pendingForm?.matches('[data-update]')) {
          sendUpdate(pendingForm);
        } else {
          pendingForm?.submit();
        }
      });
    }

    // Put this form's question and button text in the box, then show it.
    pendingForm = form;
    const yes = confirmDialog.querySelector('[data-answer="yes"]');
    confirmDialog.querySelector('.confirm-title').textContent = form.dataset.confirm;
    confirmDialog.querySelector('.confirm-detail').textContent = form.dataset.confirmDetail ?? '';
    yes.textContent = form.dataset.confirmYes ?? 'Yes';
    yes.className = `btn ${form.dataset.confirmTone === 'success' ? 'btn-primary' : 'btn-danger'}`;
    confirmDialog.showModal();
    confirmDialog.querySelector('[data-answer="no"]').focus();
  };

  // Stop the form from being sent and ask first.
  document.addEventListener('submit', event => {
    if (event.target.matches('form[data-confirm]')) {
      event.preventDefault();
      openConfirm(event.target);
    }
  });

  // ---- Login and logout show a spinning circle for 3 seconds before the next page opens ----
  // The form is sent in the background, so a wrong password shows its error and no circle.
  // How long the circle spins: 3000 milliseconds = 3 seconds.
  const REDIRECT_DELAY_MS = 3000;
  // The words shown for login and for logout.
  const redirectTargets = { login: 'your dashboard', logout: 'the login page' };

  // Builds the full-page circle and shows it.
  const showRedirect = target => {
    const overlay = document.createElement('dialog');
    overlay.className = 'redirect-overlay';
    overlay.innerHTML = `
      <div class="redirect-content" role="status" tabindex="-1" autofocus>
        <div class="redirect-spinner" aria-hidden="true"></div>
        <p class="redirect-title">Please wait</p>
        <p class="redirect-text"></p>
      </div>`;
    overlay.querySelector('.redirect-text').textContent =
      `We are redirecting you safely to ${redirectTargets[target]}…`;
    // Escape must not uncover a page that is about to be left.
    overlay.addEventListener('cancel', event => event.preventDefault());
    overlay.addEventListener('close', () => overlay.showModal());
    document.body.append(overlay);
    overlay.showModal();
  };

  // Shows the server's error on the page that is already open, as a normal failed login would.
  const showLoginError = (form, html) => {
    const page = new DOMParser().parseFromString(html, 'text/html');
    // Find the error message in the server's answer. If there is none, report that we could not show it.
    const summary = page.querySelector('form[data-redirect="login"] [data-valmsg-summary], form[data-redirect="login"] .validation-summary-errors');
    if (!summary) {
      return false;
    }
    // Put the error on the page, empty the password box and place the cursor there.
    form.querySelector('[data-valmsg-summary], .validation-summary-errors, .validation-summary-valid').replaceWith(summary);
    const password = form.querySelector('[name="Password"]');
    password.value = '';
    password.focus();
    return true;
  };

  // Runs when the login or logout form is sent.
  document.addEventListener('submit', async event => {
    const form = event.target;
    // Already prevented means the form's own validation found a mistake.
    if (!form.matches('form[data-redirect]') || event.defaultPrevented) {
      return;
    }
    // Stop the normal sending: we send the form ourselves below.
    event.preventDefault();
    // Already sending: ignore a second click.
    if (form.dataset.sending) {
      return;
    }
    form.dataset.sending = 'true';

    // Is this login or logout? Note the time and disable the button.
    const target = form.dataset.redirect;
    let started = Date.now();
    const button = form.querySelector('[type="submit"]');
    const body = new URLSearchParams(new FormData(form));
    button.disabled = true;
    // Logging out cannot be refused, so its circle starts at the click.
    if (target === 'logout') {
      showRedirect(target);
    }

    // Send the form to the server in the background.
    try {
      const response = await fetch(form.action, { method: 'POST', body });
      // The server redirected us, so it worked: wait until 3 seconds are over, then open the new page.
      if (response.redirected) {
        if (target === 'login') {
          showRedirect(target);
          started = Date.now();
        }
        await new Promise(done => setTimeout(done, REDIRECT_DELAY_MS - (Date.now() - started)));
        window.location.replace(response.url);
        return;
      }
      // Wrong password: show the error and let the user try again.
      if (target === 'login' && response.ok && showLoginError(form, await response.text())) {
        delete form.dataset.sending;
        button.disabled = false;
        return;
      }
    } catch {
      // Offline or blocked: fall through to a normal submit.
    }
    form.submit();
  });

  // ---- Saving a change (forms marked data-update): circle for 3 seconds, then a tick or a cross ----
  // Used by every admin button that changes data: create, edit, delete, deactivate, reassign and so on.
  // Replaces the plain green message with a full-page result. The form's data-update value is the
  // words on the tick, e.g. data-update="User deleted successfully".
  const UPDATE_DELAY_MS = 3000;
  const DONE_DELAY_MS = 1500;
  const wait = ms => new Promise(done => setTimeout(done, Math.max(0, ms)));
  const tickIcon = '<svg width="38" height="38" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><polyline points="20 6 9 17 4 12"/></svg>';
  const crossIcon = '<svg width="38" height="38" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>';

  // Builds the same full-page box as the login circle, with our own words.
  const showUpdating = () => {
    const overlay = document.createElement('dialog');
    overlay.className = 'redirect-overlay';
    overlay.innerHTML = `
      <div class="redirect-content" role="status" aria-live="polite" tabindex="-1" autofocus>
        <div class="redirect-spinner" aria-hidden="true"></div>
        <p class="redirect-title">Please wait</p>
        <p class="redirect-text"></p>
      </div>`;
    overlay.addEventListener('cancel', event => event.preventDefault());
    document.body.append(overlay);
    overlay.showModal();
    return overlay;
  };

  // Swaps the circle for a green tick or a red cross, with a title and a short explanation.
  const showUpdateResult = (overlay, succeeded, title, text) => {
    const icon = document.createElement('div');
    icon.className = `redirect-result ${succeeded ? 'is-success' : 'is-error'}`;
    icon.innerHTML = succeeded ? tickIcon : crossIcon;
    overlay.querySelector('.redirect-spinner').replaceWith(icon);
    overlay.querySelector('.redirect-title').textContent = title;
    overlay.querySelector('.redirect-text').textContent = text;
  };

  const sendUpdate = async form => {
    // Already sending: ignore a second click.
    if (form.dataset.sending) {
      return;
    }
    form.dataset.sending = 'true';

    const overlay = showUpdating();
    const started = Date.now();
    let succeeded = false;
    let message = 'The data could not be updated. Please try again.';
    let nextUrl = window.location.href;
    let returnedForm = null;

    // Send the form in the background. The server answers with the next page, holding its
    // success or error message, which we read instead of showing it as a banner.
    try {
      const response = await fetch(form.action, { method: 'POST', body: new URLSearchParams(new FormData(form)) });
      nextUrl = response.url;
      const page = new DOMParser().parseFromString(await response.text(), 'text/html');
      const error = page.querySelector('.alert-danger[role="alert"] span');
      const success = page.querySelector('.alert-success span');
      succeeded = response.ok && !error && Boolean(success);
      const found = (error ?? success)?.textContent.replace(/^(Success|Error):\s*/, '');
      message = found || message;

      // No redirect means the server sent the same form back with mistakes (e.g. email already used).
      if (!response.redirected && response.ok) {
        const mistakes = [...page.querySelectorAll('.validation-summary-errors li, .field-validation-error')]
          .map(element => element.textContent.trim())
          .filter(Boolean);
        if (mistakes.length > 0) {
          returnedForm = page;
          message = mistakes[0];
        }
      }
    } catch {
      // Offline or the server did not answer: keep the default error message.
    }

    // Keep the circle spinning until 3 seconds have passed, even if the server was faster.
    await wait(UPDATE_DELAY_MS - (Date.now() - started));

    if (succeeded) {
      showUpdateResult(overlay, true, form.dataset.update || 'Saved successfully', '');
      await wait(DONE_DELAY_MS);
      window.location.replace(nextUrl);
      return;
    }

    // It failed: say why, and let the user close the box to try again.
    showUpdateResult(overlay, false, 'Something went wrong', message);
    const close = document.createElement('button');
    close.type = 'button';
    close.className = 'btn btn-primary mt-4';
    close.textContent = 'OK';
    close.addEventListener('click', () => {
      if (!returnedForm) {
        window.location.reload();
        return;
      }

      // Form mistakes: show them under the right fields and keep what the user typed.
      showFormMistakes(form, returnedForm);
      overlay.close();
      overlay.remove();
      delete form.dataset.sending;
    });
    overlay.querySelector('.redirect-content').append(close);
    close.focus();
  };

  // Copies the error messages from the server's copy of the form into the form on the page.
  // Only the messages are copied, so the typed values and the page's buttons keep working.
  const showFormMistakes = (form, page) => {
    const serverForm = page.querySelector(`form[action="${form.getAttribute('action')}"]`) ?? page;
    serverForm.querySelectorAll('[data-valmsg-for]').forEach(serverMessage => {
      const field = serverMessage.dataset.valmsgFor;
      const message = form.querySelector(`[data-valmsg-for="${CSS.escape(field)}"]`);
      if (message) {
        message.className = serverMessage.className;
        message.textContent = serverMessage.textContent;
      }
      form.querySelector(`[name="${CSS.escape(field)}"]`)
        ?.classList.toggle('input-validation-error', serverMessage.classList.contains('field-validation-error'));
    });
    const serverSummary = serverForm.querySelector('[data-valmsg-summary]');
    const summary = form.querySelector('[data-valmsg-summary]');
    if (serverSummary && summary) {
      summary.className = serverSummary.className;
      summary.innerHTML = serverSummary.innerHTML;
    }
    form.querySelector('.input-validation-error')?.focus();
  };

  // A data-update form with no Yes / No question is sent the same way straight away.
  document.addEventListener('submit', event => {
    const form = event.target;
    if (form.matches('form[data-update]:not([data-confirm])') && !event.defaultPrevented) {
      event.preventDefault();
      sendUpdate(form);
    }
  });

  // ---- Live search: the results update while typing, without reloading the page ----
  // data-live-search names the element to swap; the server renders the results as usual.
  document.querySelectorAll('[data-live-search]').forEach(input => {
    const form = input.form;
    const selector = input.dataset.liveSearch;
    let timer = null;
    let request = null;

    // Runs each time the user types in the search box.
    input.addEventListener('input', () => {
      // Wait 250 milliseconds after the last key, so we do not ask the server for every letter.
      clearTimeout(timer);
      timer = setTimeout(async () => {
        const url = `${form.action}?${new URLSearchParams(new FormData(form))}`;
        // Cancel the older search, if it is still running.
        request?.abort();
        request = new AbortController();
        try {
          const response = await fetch(url, { signal: request.signal });
          // Signed out in the meantime: follow the redirect to the login page.
          if (response.redirected) {
            window.location.href = response.url;
            return;
          }
          // Take the new results from the answer and swap them into the page.
          const page = new DOMParser().parseFromString(await response.text(), 'text/html');
          document.querySelector(selector).replaceWith(page.querySelector(selector));
          const count = form.querySelector('.toolbar-count');
          if (count) {
            count.textContent = page.querySelector('.toolbar-count')?.textContent ?? '';
          }
          // Update the address bar, so the search can be refreshed or shared.
          history.replaceState(null, '', url);
        } catch (error) {
          if (error.name !== 'AbortError') {
            form.submit();
          }
        }
      }, 250);
    });
  });

  // ---- A page restored from the back / forward cache is reloaded, so the server re-checks the login ----
  window.addEventListener('pageshow', event => {
    if (event.persisted) {
      window.location.reload();
    }
  });

  // ---- Success messages fade out after a few seconds; any message can be closed ----
  document.querySelectorAll('.alert').forEach(alert => {
    // Fade the message out, then remove it.
    const hide = () => {
      alert.classList.add('is-hiding');
      setTimeout(() => alert.remove(), 400);
    };
    // The x button closes it now. Some messages also close by themselves.
    alert.querySelector('.alert-close')?.addEventListener('click', hide);
    if (alert.dataset.autodismiss) {
      setTimeout(hide, Number(alert.dataset.autodismiss));
    }
  });

  // ---- Show / hide password ----
  document.querySelectorAll('[data-password-toggle]').forEach(button => {
    const input = document.getElementById(button.dataset.passwordToggle);
    // The icons are SVG elements, which have no .hidden property, so toggle the attribute instead.
    const [showIcon, hideIcon] = button.querySelectorAll('.icon');
    hideIcon.toggleAttribute('hidden', true);
    // On click: switch between dots and readable text.
    button.addEventListener('click', () => {
      const show = input.type === 'password';
      input.type = show ? 'text' : 'password';
      showIcon.toggleAttribute('hidden', show);
      hideIcon.toggleAttribute('hidden', !show);
      button.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
    });
  });

  // ---- Password strength meter (rules match Data/IdentitySetup.cs) ----
  document.querySelectorAll('[data-strength-for]').forEach(meter => {
    const input = document.getElementById(meter.dataset.strengthFor);
    const label = meter.querySelector('.strength-label');
    const rules = document.querySelectorAll(`[data-rules-for="${input.id}"] [data-rule]`);
    // The three password rules.
    const checks = {
      length: value => value.length >= 8,
      digit: value => /\d/.test(value),
      upper: value => /[A-Z]/.test(value),
    };
    // Runs while typing: marks the rules that are met and works out the score.
    const update = () => {
      const value = input.value;
      rules.forEach(rule => rule.classList.toggle('met', checks[rule.dataset.rule](value)));
      // Score 0 to 4. The top score needs all rules, 12 characters and a symbol.
      let score = 0;
      if (value) {
        score = Object.values(checks).filter(check => check(value)).length;
        if (score === 3 && value.length >= 12 && /[^A-Za-z0-9]/.test(value)) {
          score = 4;
        }
        score = Math.max(score, 1);
      }
      // Show the score as a bar and a word.
      meter.dataset.score = score;
      label.textContent = ['', 'Weak', 'Fair', 'Good', 'Strong'][score];
    };
    input.addEventListener('input', update);
    update();
  });
})();
