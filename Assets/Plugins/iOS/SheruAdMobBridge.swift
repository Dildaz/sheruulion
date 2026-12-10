import Foundation
import UIKit
import AppTrackingTransparency
import GoogleMobileAds
import UserMessagingPlatform

@_silgen_name("Sheru_AdMob_SendMessage")
private func SheruAdMobSendMessage(_ obj: UnsafePointer<CChar>, _ method: UnsafePointer<CChar>, _ msg: UnsafePointer<CChar>)

@objc final class SheruAdMobController: NSObject {
    static let shared = SheruAdMobController()

    private var unityReceiver: String = "[SheruBhai Rich Life Manager]"
    private var bannerAd: GADBannerView?
    private var interstitialAd: GADInterstitialAd?
    private var rewardedAd: GADRewardedAd?
    private var appOpenAd: GADAppOpenAd?
    private var nativeAd: GADNativeAd?
    private var nativeAdLoader: GADAdLoader?

    private var bannerId: String = ""
    private var interstitialId: String = ""
    private var rewardedId: String = ""
    private var appOpenId: String = ""
    private var nativeId: String = ""

    private var bannerShouldBeVisible: Bool = false
    private var bannerLoaded: Bool = false
    private var isLoadingInterstitial: Bool = false
    private var isLoadingRewarded: Bool = false
    private var isLoadingAppOpen: Bool = false

    private func notifyUnity(_ method: String, _ message: String = "") {
        unityReceiver.withCString { objPtr in
            method.withCString { methodPtr in
                message.withCString { msgPtr in
                    SheruAdMobSendMessage(objPtr, methodPtr, msgPtr)
                }
            }
        }
    }

    private func topViewController() -> UIViewController? {
        guard let scene = UIApplication.shared.connectedScenes
            .first(where: { $0.activationState == .foregroundActive }) as? UIWindowScene,
              let root = scene.windows.first(where: { $0.isKeyWindow })?.rootViewController
                ?? scene.windows.first?.rootViewController
        else { return nil }

        var top = root
        while let presented = top.presentedViewController {
            top = presented
        }
        return top
    }

    func configurePrivacy(childDirected: Bool, maxRatingIndex: Int) {
        let config = GADMobileAds.sharedInstance().requestConfiguration
        config.tagForChildDirectedTreatment = NSNumber(value: childDirected)
        switch maxRatingIndex {
        case 0: config.maxAdContentRating = .general
        case 1: config.maxAdContentRating = .parentalGuidance
        case 2: config.maxAdContentRating = .teen
        default: config.maxAdContentRating = .matureAudience
        }
    }

    func initialize(bannerId: String,
                    interstitialId: String,
                    rewardedId: String,
                    appOpenId: String,
                    nativeId: String,
                    receiver: String) {
        self.unityReceiver = receiver
        self.bannerId = bannerId
        self.interstitialId = interstitialId
        self.rewardedId = rewardedId
        self.appOpenId = appOpenId
        self.nativeId = nativeId

        DispatchQueue.main.async {
            let startAdMob = {
                let params = UMPRequestParameters()
                params.tagForUnderAgeOfConsent = false

                UMPConsentInformation.sharedInstance.requestConsentInfoUpdate(with: params) { _ in
                    DispatchQueue.main.async {
                        let finishInit = {
                            GADMobileAds.sharedInstance().start { _ in
                                DispatchQueue.main.async {
                                    self.preloadConfiguredUnits()
                                    self.notifyUnity("OnAdMobInitialized", "ok")
                                }
                            }
                        }

                        if let vc = self.topViewController() {
                            UMPConsentForm.loadAndPresentIfRequired(from: vc) { _ in
                                finishInit()
                            }
                        } else {
                            finishInit()
                        }
                    }
                }
            }

            if #available(iOS 14.5, *) {
                ATTrackingManager.requestTrackingAuthorization { _ in
                    DispatchQueue.main.async {
                        startAdMob()
                    }
                }
            } else {
                startAdMob()
            }
        }
    }

    func requestConsentDialog() {
        DispatchQueue.main.async {
            guard let vc = self.topViewController() else { return }
            UMPConsentForm.presentPrivacyOptionsForm(from: vc) { error in
                if error != nil {
                    let params = UMPRequestParameters()
                    UMPConsentInformation.sharedInstance.requestConsentInfoUpdate(with: params) { _ in
                        UMPConsentForm.loadAndPresentIfRequired(from: vc) { _ in
                            self.notifyUnity("OnAdMobConsentUpdated", "ok")
                        }
                    }
                } else {
                    self.notifyUnity("OnAdMobConsentUpdated", "ok")
                }
            }
        }
    }

    private func preloadConfiguredUnits() {
        if !rewardedId.isEmpty { loadRewarded() }
        if !interstitialId.isEmpty { loadInterstitial() }
        if !appOpenId.isEmpty { loadAppOpen() }
        if !nativeId.isEmpty { loadNative() }
    }

    // MARK: - Banner
    func showBanner() {
        DispatchQueue.main.async {
            self.bannerShouldBeVisible = true
            guard !self.bannerId.isEmpty, let vc = self.topViewController() else { return }
            if let existing = self.bannerAd {
                let showNow = self.bannerLoaded
                existing.isHidden = !showNow
                existing.isUserInteractionEnabled = showNow
                return
            }

            let banner = GADBannerView(adSize: GADAdSizeBanner)
            banner.adUnitID = self.bannerId
            banner.rootViewController = vc
            banner.delegate = self
            banner.translatesAutoresizingMaskIntoConstraints = false
            // Stay hidden and non-interactive until a real ad actually loads
            banner.isHidden = true
            banner.isUserInteractionEnabled = false
            vc.view.addSubview(banner)

            NSLayoutConstraint.activate([
                banner.centerXAnchor.constraint(equalTo: vc.view.centerXAnchor),
                banner.topAnchor.constraint(equalTo: vc.view.safeAreaLayoutGuide.topAnchor, constant: 6),
                banner.widthAnchor.constraint(equalToConstant: 320),
                banner.heightAnchor.constraint(equalToConstant: 50)
            ])

            banner.load(GADRequest())
            self.bannerAd = banner
        }
    }

    func hideBanner() {
        DispatchQueue.main.async {
            self.bannerShouldBeVisible = false
            self.bannerAd?.isHidden = true
            self.bannerAd?.isUserInteractionEnabled = false
        }
    }

    func destroyBanner() {
        DispatchQueue.main.async {
            self.bannerShouldBeVisible = false
            self.bannerLoaded = false
            self.bannerAd?.removeFromSuperview()
            self.bannerAd = nil
        }
    }

    // MARK: - Interstitial
    func loadInterstitial() {
        DispatchQueue.main.async {
            guard !self.interstitialId.isEmpty, !self.isLoadingInterstitial else { return }
            self.isLoadingInterstitial = true
            GADInterstitialAd.load(withAdUnitID: self.interstitialId, request: GADRequest()) { ad, error in
                DispatchQueue.main.async {
                    self.isLoadingInterstitial = false
                    if let error = error {
                        print("[SheruAdMob] Interstitial load failed: \(error.localizedDescription)")
                        self.interstitialAd = nil
                        return
                    }
                    ad?.fullScreenContentDelegate = self
                    self.interstitialAd = ad
                }
            }
        }
    }

    func showInterstitial() {
        DispatchQueue.main.async {
            guard let vc = self.topViewController(), let ad = self.interstitialAd else {
                self.loadInterstitial()
                return
            }
            self.interstitialAd = nil
            ad.present(fromRootViewController: vc)
        }
    }

    // MARK: - Rewarded
    func loadRewarded() {
        DispatchQueue.main.async {
            guard !self.rewardedId.isEmpty, !self.isLoadingRewarded else { return }
            self.isLoadingRewarded = true
            GADRewardedAd.load(withAdUnitID: self.rewardedId, request: GADRequest()) { ad, error in
                DispatchQueue.main.async {
                    self.isLoadingRewarded = false
                    if let error = error {
                        print("[SheruAdMob] Rewarded load failed: \(error.localizedDescription)")
                        self.rewardedAd = nil
                        return
                    }
                    ad?.fullScreenContentDelegate = self
                    self.rewardedAd = ad
                }
            }
        }
    }

    func showRewarded() {
        DispatchQueue.main.async {
            guard let vc = self.topViewController(), let ad = self.rewardedAd else {
                self.loadRewarded()
                self.notifyUnity("OnAdMobRewardFailed", "not_ready")
                return
            }
            self.rewardedAd = nil
            ad.present(fromRootViewController: vc) {
                let amount = ad.adReward.amount
                self.notifyUnity("OnAdMobRewardEarned", "\(amount)")
            }
        }
    }

    // MARK: - App Open
    func loadAppOpen() {
        DispatchQueue.main.async {
            guard !self.appOpenId.isEmpty, !self.isLoadingAppOpen else { return }
            self.isLoadingAppOpen = true
            GADAppOpenAd.load(withAdUnitID: self.appOpenId, request: GADRequest()) { ad, error in
                DispatchQueue.main.async {
                    self.isLoadingAppOpen = false
                    if let error = error {
                        print("[SheruAdMob] AppOpen load failed: \(error.localizedDescription)")
                        self.appOpenAd = nil
                        return
                    }
                    ad?.fullScreenContentDelegate = self
                    self.appOpenAd = ad
                }
            }
        }
    }

    func showAppOpen() {
        DispatchQueue.main.async {
            guard let vc = self.topViewController(), let ad = self.appOpenAd else {
                self.loadAppOpen()
                return
            }
            self.appOpenAd = nil
            ad.present(fromRootViewController: vc)
        }
    }

    // MARK: - Native
    func loadNative() {
        DispatchQueue.main.async {
            guard !self.nativeId.isEmpty else { return }
            self.nativeAd = nil
            let loader = GADAdLoader(
                adUnitID: self.nativeId,
                rootViewController: self.topViewController(),
                adTypes: [.native],
                options: nil
            )
            loader.delegate = self
            loader.load(GADRequest())
            self.nativeAdLoader = loader
        }
    }
}

extension SheruAdMobController: GADBannerViewDelegate {
    func bannerViewDidReceiveAd(_ bannerView: GADBannerView) {
        DispatchQueue.main.async {
            self.bannerLoaded = true
            let showNow = self.bannerShouldBeVisible
            bannerView.isHidden = !showNow
            bannerView.isUserInteractionEnabled = showNow
        }
    }

    func bannerView(_ bannerView: GADBannerView, didFailToReceiveAdWithError error: Error) {
        DispatchQueue.main.async {
            self.bannerLoaded = false
            bannerView.isHidden = true
            bannerView.isUserInteractionEnabled = false
        }
    }
}

extension SheruAdMobController: GADFullScreenContentDelegate {
    func adDidDismissFullScreenContent(_ ad: GADFullScreenPresentingAd) {
        if ad is GADInterstitialAd {
            loadInterstitial()
        } else if ad is GADRewardedAd {
            loadRewarded()
        } else if ad is GADAppOpenAd {
            loadAppOpen()
        }
    }

    func ad(_ ad: GADFullScreenPresentingAd, didFailToPresentFullScreenContentWithError error: Error) {
        if ad is GADInterstitialAd {
            loadInterstitial()
        } else if ad is GADRewardedAd {
            notifyUnity("OnAdMobRewardFailed", error.localizedDescription)
            loadRewarded()
        } else if ad is GADAppOpenAd {
            loadAppOpen()
        }
    }
}

extension SheruAdMobController: GADNativeAdLoaderDelegate {
    func adLoader(_ adLoader: GADAdLoader, didReceive nativeAd: GADNativeAd) {
        self.nativeAd = nativeAd
        notifyUnity("OnAdMobNativeLoaded", nativeId)
    }

    func adLoader(_ adLoader: GADAdLoader, didFailToReceiveAdWithError error: Error) {
        notifyUnity("OnAdMobNativeFailed", error.localizedDescription)
    }
}

// MARK: - C Exports for Unity DllImport("__Internal")
@_cdecl("Sheru_AdMob_ConfigurePrivacy")
public func Sheru_AdMob_ConfigurePrivacy(_ childDirected: Bool, _ maxRatingIndex: Int32) {
    SheruAdMobController.shared.configurePrivacy(childDirected: childDirected, maxRatingIndex: Int(maxRatingIndex))
}

@_cdecl("Sheru_AdMob_Initialize")
public func Sheru_AdMob_Initialize(
    _ bannerId: UnsafePointer<CChar>?,
    _ interstitialId: UnsafePointer<CChar>?,
    _ rewardedId: UnsafePointer<CChar>?,
    _ appOpenId: UnsafePointer<CChar>?,
    _ nativeId: UnsafePointer<CChar>?,
    _ receiver: UnsafePointer<CChar>?) {
    SheruAdMobController.shared.initialize(
        bannerId: bannerId.map { String(cString: $0) } ?? "",
        interstitialId: interstitialId.map { String(cString: $0) } ?? "",
        rewardedId: rewardedId.map { String(cString: $0) } ?? "",
        appOpenId: appOpenId.map { String(cString: $0) } ?? "",
        nativeId: nativeId.map { String(cString: $0) } ?? "",
        receiver: receiver.map { String(cString: $0) } ?? "[SheruBhai Rich Life Manager]"
    )
}

@_cdecl("Sheru_AdMob_RequestConsent")
public func Sheru_AdMob_RequestConsent() {
    SheruAdMobController.shared.requestConsentDialog()
}

@_cdecl("Sheru_AdMob_ShowBanner")
public func Sheru_AdMob_ShowBanner() {
    SheruAdMobController.shared.showBanner()
}

@_cdecl("Sheru_AdMob_HideBanner")
public func Sheru_AdMob_HideBanner() {
    SheruAdMobController.shared.hideBanner()
}

@_cdecl("Sheru_AdMob_ShowInterstitial")
public func Sheru_AdMob_ShowInterstitial() {
    SheruAdMobController.shared.showInterstitial()
}

@_cdecl("Sheru_AdMob_ShowRewarded")
public func Sheru_AdMob_ShowRewarded() {
    SheruAdMobController.shared.showRewarded()
}

@_cdecl("Sheru_AdMob_ShowAppOpen")
public func Sheru_AdMob_ShowAppOpen() {
    SheruAdMobController.shared.showAppOpen()
}
