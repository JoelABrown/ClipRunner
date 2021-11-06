using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;
using BMDSwitcherAPI;

namespace Mooseware.ClipRunner.AtemApi
{
    internal class AtemSwitcher
    {
		private readonly IBMDSwitcher switcher;

		public AtemSwitcher(IBMDSwitcher switcher)
		{
			this.switcher = switcher;
		}

		public IEnumerable<IBMDSwitcherMixEffectBlock> MixEffectBlocks
		{
			get
			{
				// Create a mix effect block iterator
				switcher.CreateIterator(typeof(IBMDSwitcherMixEffectBlockIterator).GUID, out IntPtr meIteratorPtr);
				if (!(Marshal.GetObjectForIUnknown(meIteratorPtr) is IBMDSwitcherMixEffectBlockIterator meIterator))
				{
					yield break;
				}

				// Iterate through all mix effect blocks
				while (true)
				{
					meIterator.Next(out IBMDSwitcherMixEffectBlock me);
					if (me != null)
					{
						yield return me;
					}
					else
					{
						yield break;
					}
				}
			}
		}

		public IEnumerable<IBMDSwitcherInput> SwitcherInputs
		{
			get
			{
				// Create an input iterator
				switcher.CreateIterator(typeof(IBMDSwitcherInputIterator).GUID, out IntPtr inputIteratorPtr);
				if (!(Marshal.GetObjectForIUnknown(inputIteratorPtr) is IBMDSwitcherInputIterator inputIterator))
				{
					yield break;
				}
				// Scan through all inputs
				while (true)
				{
                    inputIterator.Next(out IBMDSwitcherInput input);
                    if (input != null)
                    {
                        yield return input;
                    }
                    else
                    {
                        yield break;
                    }
                }
            }
        }

        public string TempGetAuxOut()
        {
            string result = string.Empty;

            //IBMDSwitcherInputAux switcherInputAux = (IBMDSwitcherInputAux)switcher;
            //switcherInputAux.GetInputSource(out long inputType);
            //result = inputType.ToString();

            IBMDSwitcherInput switcherInput = (IBMDSwitcherInput)switcher;
            switcherInput.GetAvailableExternalPortTypes(out _BMDSwitcherExternalPortType type);
            result = type.ToString();

            return result;
        }

		public void RunMacro(uint macroIndex)
        {
            // Use the index
            IBMDSwitcherMacroControl switcherMacroControl = (IBMDSwitcherMacroControl)switcher;
            switcherMacroControl.Run(macroIndex);

            ////public int RunMacro(uint index)
            ////{
            ////	this.Connect();
            ////	IBMDSwitcherMacroControl switcherMacroControl = (IBMDSwitcherMacroControl)this.switcher;
            ////	switcherMacroControl.Run(index);
            ////}

            //switcher.CreateIterator(typeof(IBMDSwitcherMacroPool).GUID, out IntPtr macroIteratorPtr);
            //if (!(Marshal.GetObjectForIUnknown(macroIteratorPtr) is IBMDSwitcherMacroPool))
            //            {
            //	yield break;
            //            }
            //// Scan through all the macros
            //while (true)
            //            {
            //	macroIteratorPtr.Nex
            //            }
            //foreach (var macro in 
            //{

            //}
        }

        public List<Macro> Macros
		{
			get
			{
				List<Macro> results = new List<Macro>();

                IBMDSwitcherMacroPool switcherMacroPool = (IBMDSwitcherMacroPool)switcher;
                switcherMacroPool.GetMaxCount(out uint macroCount);

				for (uint i=0; i<macroCount; i++)
                {
                    switcherMacroPool.GetName(i, out string macroName);
					if (macroName == null || macroName.Length == 0)
                    {
						macroName = "{null}";
                    }
					switcherMacroPool.GetDescription(i, out string macroDescription);
					if (macroDescription == null)
                    {
						macroDescription = string.Empty;
                    }
					if (macroName != "{null}")
					{
                        Macro macro = new Macro
                        {
                            Index = i,
                            Name = macroName,
                            Description = macroDescription
                        };

                        results.Add(macro);
					}
                }

                return results;
            }
        }
    }
}

