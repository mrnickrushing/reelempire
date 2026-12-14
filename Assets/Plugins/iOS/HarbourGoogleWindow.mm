// Reel Empire: Sign in with Google on iPhone and iPad (GoogleAccount.cs). Shows Google's page in
// ASWebAuthenticationSession, the system's secure sign-in window. The game asks every frame for the answer:
// "" while the window is up, the address Google sent the window back to, "!cancelled" or "!failed".
#import <AuthenticationServices/AuthenticationServices.h>
#import <UIKit/UIKit.h>

extern "C" UIViewController* UnityGetGLViewController();

@interface HarbourWindowHost : NSObject <ASWebAuthenticationPresentationContextProviding>
@end

@implementation HarbourWindowHost
- (ASPresentationAnchor)presentationAnchorForWebAuthenticationSession:(ASWebAuthenticationSession*)session
{
    UIWindow* window = UnityGetGLViewController().view.window;
    return window != nil ? window : [[UIWindow alloc] init];
}
@end

static ASWebAuthenticationSession* harbourWindow;
static HarbourWindowHost* harbourHost;
static NSString* harbourAnswer = @"";

extern "C" bool HarbourGoogleWindowOpen(const char* page, const char* scheme)
{
    NSURL* address = [NSURL URLWithString:[NSString stringWithUTF8String:page]];
    if (address == nil) return false;
    harbourAnswer = @"";
    [harbourWindow cancel];       // an older window still up never answers for this one
    __block ASWebAuthenticationSession* mine = nil;
    mine = [[ASWebAuthenticationSession alloc] initWithURL:address
                                         callbackURLScheme:[NSString stringWithUTF8String:scheme]
                                         completionHandler:^(NSURL* back, NSError* error) {
        dispatch_async(dispatch_get_main_queue(), ^{
            if (mine != harbourWindow) { mine = nil; return; }       // a window given up on or replaced
            if (back) harbourAnswer = back.absoluteString;
            else harbourAnswer = error.code == ASWebAuthenticationSessionErrorCodeCanceledLogin ? @"!cancelled" : @"!failed";
            harbourWindow = nil; mine = nil;
        });
    }];
    harbourWindow = mine;
    if (harbourHost == nil) harbourHost = [HarbourWindowHost new];
    harbourWindow.presentationContextProvider = harbourHost;
    if (![harbourWindow start]) { harbourWindow = nil; return false; }
    return true;
}

// The game gave up waiting: the window is closed and whatever it says later is ignored.
extern "C" void HarbourGoogleWindowClose()
{
    ASWebAuthenticationSession* gone = harbourWindow;
    harbourWindow = nil;
    harbourAnswer = @"";
    [gone cancel];
}

// The answer once (it is cleared as it is read); Unity frees the copy.
extern "C" char* HarbourGoogleWindowAnswer()
{
    const char* now = harbourAnswer.UTF8String;
    char* copy = strdup(now != NULL ? now : "");
    if (harbourAnswer.length > 0) harbourAnswer = @"";
    return copy;
}
