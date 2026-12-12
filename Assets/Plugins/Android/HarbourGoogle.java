package com.rushingtech.reel;

import android.app.Activity;
import android.os.CancellationSignal;
import android.os.Handler;
import android.os.Looper;

import androidx.credentials.ClearCredentialStateRequest;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.ClearCredentialException;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;

import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

import java.util.concurrent.Executor;
import java.util.concurrent.atomic.AtomicReference;

/**
 * Reel Empire's Sign in with Google. One request at a time: begin() shows Google's sheet, and the game asks
 * outcome() each frame until it is no longer WAITING (Game/Platform/GoogleAccount.cs). No callbacks into Unity.
 */
public final class HarbourGoogle {
    public static final String WAITING = "";
    public static final String CANCELLED = "!cancelled";
    public static final String FAILED = "!failed";

    private final Activity activity;
    private final Handler main = new Handler(Looper.getMainLooper());
    private final Executor onMain = new Executor() {
        @Override public void execute(Runnable work) { main.post(work); }
    };
    private final AtomicReference<String> outcome = new AtomicReference<>(WAITING);
    private final AtomicReference<CancellationSignal> stopper = new AtomicReference<>();

    public HarbourGoogle(Activity activity) { this.activity = activity; }

    /** The ID token, CANCELLED, FAILED, or WAITING while the sheet is still up. */
    public String outcome() { return outcome.get(); }

    public void begin(final String webClientId) {
        outcome.set(WAITING);
        final CancellationSignal stop = new CancellationSignal();
        stopper.set(stop);
        main.post(new Runnable() {
            @Override public void run() {
                try {
                    GetCredentialRequest request = new GetCredentialRequest.Builder()
                        .addCredentialOption(new GetSignInWithGoogleOption.Builder(webClientId).build())
                        .build();
                    CredentialManager.create(activity).getCredentialAsync(activity, request, stop, onMain,
                        new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                            @Override public void onResult(GetCredentialResponse response) {
                                String token = null;
                                try {
                                    if (GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(response.getCredential().getType()))
                                        token = GoogleIdTokenCredential.createFrom(response.getCredential().getData()).getIdToken();
                                } catch (Exception unreadable) { token = null; }
                                outcome.set(token == null || token.isEmpty() ? FAILED : token);
                            }

                            @Override public void onError(GetCredentialException e) {
                                outcome.set(e instanceof GetCredentialCancellationException ? CANCELLED : FAILED);
                            }
                        });
                } catch (Throwable missing) {
                    outcome.set(FAILED);
                }
            }
        });
    }

    /** The game stopped waiting: the sheet's request is withdrawn so a later one starts clean. */
    public void giveUp() {
        CancellationSignal stop = stopper.getAndSet(null);
        if (stop != null) stop.cancel();
    }

    /** Signing out in the game: Android drops the remembered account so the chooser comes back next time. */
    public void end() {
        main.post(new Runnable() {
            @Override public void run() {
                try {
                    CredentialManager.create(activity).clearCredentialStateAsync(new ClearCredentialStateRequest(), new CancellationSignal(), onMain,
                        new CredentialManagerCallback<Void, ClearCredentialException>() {
                            @Override public void onResult(Void v) { }
                            @Override public void onError(ClearCredentialException e) { }
                        });
                } catch (Throwable ignored) { }
            }
        });
    }
}
