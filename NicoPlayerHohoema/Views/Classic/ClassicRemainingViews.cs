using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Views { public sealed partial class BlankPage:Page { public BlankPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class ChannelVideoPage:Page { public ChannelVideoPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class DebugPage:Page { public DebugPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);} void ForceThrowException(object sender,Windows.UI.Xaml.RoutedEventArgs e){System.Diagnostics.Debug.WriteLine("Classic diagnostic output verified.");} } }
namespace NicoPlayerHohoema.Views { public sealed partial class FollowManagePage:Page { public FollowManagePage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class MylistPage:Page { public MylistPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class RecommendPage:Page { public RecommendPage(){InitializeComponent();}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class SearchResultMylistPage:Page { public SearchResultMylistPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class SearchSummaryPage:Page { public SearchSummaryPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class SplashPage:Page { public SplashPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class SubscriptionPage_Mobile:Page { public SubscriptionPage_Mobile(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class SubscriptionPage:Page { public SubscriptionPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class TimeshiftPage:Page { public TimeshiftPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class UserInfoPage:Page { public UserInfoPage(){InitializeComponent();}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class UserMylistPage:Page { public UserMylistPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class UserVideoPage:Page { public UserVideoPage(){InitializeComponent();}  } }
namespace NicoPlayerHohoema.Views.Controls { public sealed partial class LiveVideoListItem:UserControl { public LiveVideoListItem(){InitializeComponent();} } }
namespace NicoPlayerHohoema.Views { public sealed partial class MylistListItem:UserControl { public MylistListItem(){InitializeComponent();} } }
namespace NicoPlayerHohoema.Views.HohoemaListItem { public sealed partial class HohoemaListItemCard:UserControl { public HohoemaListItemCard(){InitializeComponent();} } }
namespace NicoPlayerHohoema.Views.HohoemaListItem { public sealed partial class HohoemaListItemMiniCard:UserControl { public HohoemaListItemMiniCard(){InitializeComponent();} } }
namespace NicoPlayerHohoema.Views.Controls { public sealed partial class VideoInfoControl_TV:UserControl { public VideoInfoControl_TV(){InitializeComponent();} } }
namespace NicoPlayerHohoema.Views.Pages.Subscription { public sealed partial class SubscriptionControl:UserControl { public SubscriptionControl(){InitializeComponent();} } }
namespace NicoPlayerHohoema.Views.Controls { public sealed partial class IchibaItemCard:UserControl { public IchibaItemCard(){InitializeComponent();} } }
namespace NicoPlayerHohoema.Views { public sealed partial class PrologueIntroductionPage:Page { public PrologueIntroductionPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class NicoAccountIntroductionPage:Page { public NicoAccountIntroductionPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class VideoCacheIntroductionPage:Page { public VideoCacheIntroductionPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }
namespace NicoPlayerHohoema.Views { public sealed partial class EpilogueIntroductionPage:Page { public EpilogueIntroductionPage(){InitializeComponent();ClassicUnconnectedPage.Attach(this);}  } }

