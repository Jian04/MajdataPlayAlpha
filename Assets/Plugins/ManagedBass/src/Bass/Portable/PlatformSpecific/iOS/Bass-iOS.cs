using System;
using System.Runtime.InteropServices;
using ManagedBass.Interop;

namespace ManagedBass
{
    public static partial class Bass
    {
        /// <summary>
        /// Keeps the static notification callback alive while BASS can call it.
        /// </summary>
        static readonly IOSNotifyProcedure iosnproc = OnIOSNotify;

        static event IOSNotifyProcedure _iosnotify;

        /// <summary>
        /// Raises <see cref="IOSNotification"/>.
        /// </summary>
        /// <param name="Status">The notification status.</param>
        [MonoPInvokeCallback(typeof(IOSNotifyProcedure))]
        static void OnIOSNotify(IOSNotify Status)
        {
            _iosnotify?.Invoke(Status);
        }

        /// <summary>
        /// Fired when an iOS Audio Session Notification occurs.
        /// </summary>
        public static event IOSNotifyProcedure IOSNotification
        {
            add
            {
                if (_iosnotify == null)
                    Configure(Configuration.IOSNotify, Marshal.GetFunctionPointerForDelegate(iosnproc));

                _iosnotify += value;
            }
            remove
            {
                _iosnotify -= value;

                if (_iosnotify == null)
                    Configure(Configuration.IOSNotify, IntPtr.Zero);
            }
        }

        /// <summary>
        /// Gets or Sets the iOS Audio session category management flags.
        /// </summary>
        public static IOSMixAudioFlags IOSMixAudio
        {
            get => (IOSMixAudioFlags)GetConfig(Configuration.IOSMixAudio);
            set => Configure(Configuration.IOSMixAudio, (int)value);
        }

        /// <summary>
        /// When set to true, disables BASS' audio session category management so that the app can handle that itself.
        /// The <see cref="IOSMixAudio"/>, <see cref="IOSSpeaker"/> and <see cref="PlaybackBufferLength"/> settings will have no effect in that case.
        /// </summary>
        public static bool IOSNoCategory
        {
            get => GetConfigBool(Configuration.IOSNoCategory);
            set => Configure(Configuration.IOSNoCategory, value);
        }

        /// <summary>
        /// When set to true, sends the output to the speaker instead of the receiver.
        /// Enables kAudioSessionPropert_OverrideCategoryDefaultToSpeaker.
        /// The default setting is false.
        /// </summary>
        public static bool IOSSpeaker
        {
            get => GetConfigBool(Configuration.IOSSpeaker);
            set => Configure(Configuration.IOSSpeaker, value);
        }
    }
}