#import <AppTrackingTransparency/AppTrackingTransparency.h>
#import <UIKit/UIKit.h>

extern "C" int LabTrackingStatus() {
    if (@available(iOS 14, *)) return (int)[ATTrackingManager trackingAuthorizationStatus];
    return 2;
}
extern "C" void LabRequestTracking() {
    dispatch_async(dispatch_get_main_queue(), ^{
        if (@available(iOS 14, *)) {
            if ([ATTrackingManager trackingAuthorizationStatus] != ATTrackingManagerAuthorizationStatusNotDetermined) return;
            void (^request)(void) = ^{
                if ([ATTrackingManager trackingAuthorizationStatus] == ATTrackingManagerAuthorizationStatusNotDetermined)
                    [ATTrackingManager requestTrackingAuthorizationWithCompletionHandler:^(ATTrackingManagerAuthorizationStatus status) {}];
            };
            if ([UIApplication sharedApplication].applicationState == UIApplicationStateActive) {
                request();
            } else {
                // Unity services can start before the first active iOS frame.
                NSNotificationCenter *center = [NSNotificationCenter defaultCenter];
                __block id observer = nil;
                observer = [center addObserverForName:UIApplicationDidBecomeActiveNotification object:nil
                    queue:[NSOperationQueue mainQueue] usingBlock:^(NSNotification *note) {
                        [center removeObserver:observer];
                        observer = nil;
                        request();
                    }];
            }
        }
    });
}
